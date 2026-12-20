using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL4;

namespace UnitySceneExporter;

internal sealed class SceneView : GLControl
{
    const string VertexShader = """
        #version 330 core
        layout(location=0) in vec3 position;
        layout(location=1) in vec2 uv;
        uniform mat4 viewProjection;
        out vec2 tex;
        out vec3 world;
        void main() {
            world=position;
            tex=uv;
            gl_Position=viewProjection*vec4(position,1);
        }
        """;
    const string FragmentShader = """
        #version 330 core
        in vec2 tex;
        in vec3 world;
        out vec4 color;
        uniform sampler2D diffuse;
        uniform int pick;
        uniform int lit;
        uniform int lightCount;
        uniform vec4 lights[24];
        uniform float exposure;

        vec3 illumination(vec3 normal) {
            vec3 result=vec3(0.055);
            for(int i=0;i<lightCount;i++) {
                vec4 pos=lights[3*i];
                vec4 axis=lights[3*i+1];
                vec4 radiance=lights[3*i+2];
                vec3 toward=-axis.xyz;
                float attenuation=1.0;
                if(pos.w>0.0) {
                    vec3 delta=pos.xyz-world;
                    float dist2=max(dot(delta,delta),0.00001);
                    float ratio=dist2/(pos.w*pos.w);
                    if(ratio>=1.0) continue;
                    toward=delta*inversesqrt(dist2);
                    attenuation=(1.0-ratio)*(1.0-ratio)/(1.0+25.0*ratio);
                    if(axis.w>-1.5)
                        attenuation*=smoothstep(axis.w,max(axis.w+0.0001,radiance.w),dot(-toward,axis.xyz));
                }
                result+=radiance.rgb*attenuation*max(0.0,dot(normal,toward));
            }
            return result;
        }
        void main() {
            vec4 base=texture(diffuse,tex);
            if(base.a<0.03) discard;
            if(pick>0) {
                color=vec4(vec3(pick&255,(pick>>8)&255,(pick>>16)&255)/255.0,1.0);
                return;
            }
            if(lit==1) {
                vec3 normal=normalize(cross(dFdx(world),dFdy(world)));
                base.rgb*=0.4+0.6*max(0.0,dot(normal,normalize(vec3(1,2,1))));
            }
            if(lit==2) {
                vec3 normal=normalize(cross(dFdx(world),dFdy(world)));
                vec3 hdr=pow(base.rgb,vec3(2.2))*illumination(normal)*exposure;
                base.rgb=pow(max(vec3(0),hdr/(1.0+hdr)),vec3(1.0/2.2));
            }
            if(pick<0) base.rgb=mix(base.rgb,vec3(0.20,0.65,1.0),0.23);
            color=base;
        }
        """;

    sealed record Part(Node Owner,int Start,int Count,int Texture,Vector3 Center,float Radius)
    {
        public int ArrayId;
        public float Depth;
        public readonly bool Mirrored = Owner.World.GetDeterminant() < 0;
        public float[] Lights=[];
    }

    readonly List<Part> solid=new(), alpha=new(), sorted=new();
    readonly Dictionary<BitmapSource,int> textures=new();
    readonly Dictionary<Node,Rect3D> bounds=new();
    readonly List<Node> picked=new();
    internal bool HideInactive;
    internal Node? PreviewNode,Selection;
    readonly HashSet<Node> hidden=new();
    HashSet<Node>? isolated;
    int program,vao,vbo,ebo,white,matrixLocation,pickLocation,lightLocation;
    int countLocation,lightsLocation,exposureLocation;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Shading Mode { get; set; }
    internal bool CullBackFaces;
    public float Exposure;
    public int ActiveLights {get; private set;}
    public int Drawn {get; private set;}
    public string Device => GL.GetString(StringName.Renderer);
    public PerspectiveCamera Camera {get;}=new() {FieldOfView=65,NearPlaneDistance=.015,FarPlaneDistance=50000};

    readonly List<(int vao,int vbo,int ebo)> buffers=new();
    void NewBuffers()
    {
        vao=GL.GenVertexArray();
        GL.BindVertexArray(vao);
        vbo=GL.GenBuffer();
        ebo=GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);
        GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,20,0);
        GL.VertexAttribPointer(1,2,VertexAttribPointerType.Float,false,20,12);
        GL.EnableVertexAttribArray(0);
        GL.EnableVertexAttribArray(1);
        buffers.Add((vao,vbo,ebo));
    }
    void FreeBuffers()
    {
        foreach(var b in buffers)
        {
            GL.DeleteBuffer(b.vbo);
            GL.DeleteBuffer(b.ebo);
            GL.DeleteVertexArray(b.vao);
        }
        buffers.Clear();
        vao=0;
    }

    static int Compile(ShaderType type,string source)
    {
        int shader=GL.CreateShader(type);
        GL.ShaderSource(shader,source);
        GL.CompileShader(shader);
        GL.GetShader(shader,ShaderParameter.CompileStatus,out int ok);
        if(ok==0) throw new InvalidOperationException(GL.GetShaderInfoLog(shader));
        return shader;
    }

    void Initialize()
    {
        int vertex=Compile(ShaderType.VertexShader,VertexShader);
        int fragment=Compile(ShaderType.FragmentShader,FragmentShader);
        program=GL.CreateProgram();
        GL.AttachShader(program,vertex);
        GL.AttachShader(program,fragment);
        GL.LinkProgram(program);
        GL.DeleteShader(vertex);
        GL.DeleteShader(fragment);
        GL.GetProgram(program,GetProgramParameterName.LinkStatus,out int ok);
        if(ok==0) throw new InvalidOperationException(GL.GetProgramInfoLog(program));
        matrixLocation=GL.GetUniformLocation(program,"viewProjection");
        pickLocation=GL.GetUniformLocation(program,"pick");
        lightLocation=GL.GetUniformLocation(program,"lit");
        countLocation=GL.GetUniformLocation(program,"lightCount");
        lightsLocation=GL.GetUniformLocation(program,"lights[0]");
        exposureLocation=GL.GetUniformLocation(program,"exposure");
        white=Upload(1,1,new byte[]{160,145,128,255});
        GL.Enable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Dither);
        GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);
    }

    static int Upload(int width,int height,byte[] pixels)
    {
        int id=GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D,id);
        GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba8,width,height,0,PixelFormat.Bgra,PixelType.UnsignedByte,pixels);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.LinearMipmapLinear);
        return id;
    }

    int Texture(BitmapSource? image)
    {
        if(image==null) return white;
        if(textures.TryGetValue(image,out int texture)) return texture;
        byte[] pixels=new byte[image.PixelWidth*image.PixelHeight*4];
        image.CopyPixels(pixels,image.PixelWidth*4,0);
        return textures[image]=Upload(image.PixelWidth,image.PixelHeight,pixels);
    }

    public void SetScene(SceneData? scene)
    {
        MakeCurrent();
        if(program==0) Initialize();
        foreach(int texture in textures.Values) GL.DeleteTexture(texture);
        textures.Clear();
        FreeBuffers();
        solid.Clear();
        alpha.Clear();
        sorted.Clear();
        picked.Clear();
        bounds.Clear();
        forced.Clear();
        hidden.Clear();
        isolated=null;
        Invalidate();
        ActiveLights=0;
        if(scene==null) return;
        Append(scene,scene.Roots,Lamp.Collect(scene));
    }

    public async System.Threading.Tasks.Task AppendAsync(SceneData scene,Node root)
    {
        var existing=solid.Concat(alpha).ToArray();
        var lamps=Lamp.Collect(scene);
        var lighting=await System.Threading.Tasks.Task.Run(()=>
            existing.Select(p=>Lamp.SelectFor(lamps,p.Center,p.Radius)).ToArray());
        if(IsDisposed) return;
        // Yield between texture uploads; drawing continues with the existing buffers.
        var timer=System.Diagnostics.Stopwatch.StartNew();
        foreach(var material in root.Walk().Where(n=>n.Visible).SelectMany(n=>n.Materials).Distinct())
        {
            if(material.Preview==null || textures.ContainsKey(material.Preview)) continue;
            MakeCurrent();
            Texture(material.Preview);
            if(timer.ElapsedMilliseconds<20) continue;
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(IsDisposed) return;
            timer.Restart();
        }
        MakeCurrent();
        Append(scene,[root],lamps);
        for(int i=0;i<existing.Length;i++) existing[i].Lights=lighting[i];
        Invalidate();
    }

    void Append(SceneData scene,IEnumerable<Node> roots,Lamp[] lamps)
    {
        NewBuffers();
        ActiveLights=lamps.Length;
        var vertices=new List<float>();
        var indices=new List<int>();
        foreach(var node in roots.SelectMany(root=>root.Walk()))
        {
            if(!node.Visible || node.Geometry is not Geometry g) continue;
            var box=Rect3D.Empty;
            foreach(int i in Exporter.Parts(node))
            {
                if(g.Parts[i].Length==0) continue;
                var surface=node.Materials.ElementAtOrDefault(i-node.FirstPart);
                var map=surface?.Base;
                var min=new Vector3(float.MaxValue);
                var max=new Vector3(float.MinValue);
                int start=indices.Count;
                var remap=new Dictionary<int,int>();
                foreach(int index in g.Parts[i])
                {
                    if(!remap.TryGetValue(index,out int local))
                    {
                        local=vertices.Count/5;
                        remap.Add(index,local);
                        var v=Vector3.Transform(g.Vertices[index],node.World);
                        min=Vector3.Min(min,v);
                        max=Vector3.Max(max,v);
                        var uv=g.UV.Length==0?Vector2.Zero:g.UV[index];
                        if(map!=null) uv=uv*map.Scale+map.Offset;
                        vertices.Add(v.X);
                        vertices.Add(v.Y);
                        vertices.Add(v.Z);
                        vertices.Add(uv.X);
                        vertices.Add(1-uv.Y);
                    }
                    indices.Add(local);
                }
                box.Union(new Point3D(min.X,min.Y,min.Z));
                box.Union(new Point3D(max.X,max.Y,max.Z));
                var list=surface?.Transparent==true?alpha:solid;
                var part=new Part(node,start,indices.Count-start,Texture(surface?.Preview),(min+max)/2,(max-min).Length()/2);
                part.ArrayId=vao;
                part.Lights=Lamp.SelectFor(lamps,part.Center,part.Radius);
                list.Add(part);
            }
            if(!box.IsEmpty) bounds[node]=box;
        }
        solid.Sort((a,b)=>a.Texture.CompareTo(b.Texture));
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BufferData(BufferTarget.ArrayBuffer,vertices.Count*4,vertices.ToArray(),BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer,indices.Count*4,indices.ToArray(),BufferUsageHint.StaticDraw);
    }

    public Rect3D BoundsOf(IEnumerable<Node> nodes)
    {
        var box=Rect3D.Empty;
        foreach(var n in nodes) if(bounds.TryGetValue(n,out var b)) box.Union(b);
        return box;
    }

    readonly HashSet<Node> forced=new();
    internal bool IsHidden(Node node)=>hidden.Contains(node) || (isolated!=null && !isolated.Contains(node)) ||
        (HideInactive && !node.ActiveInHierarchy && !forced.Contains(node));
    public void Hide(Node node)
    {
        foreach(var n in node.Walk()) { hidden.Add(n); forced.Remove(n); }
        Invalidate();
    }
    public void ShowBranch(Node node)
    {
        foreach(var n in node.Walk())
        {
            hidden.Remove(n);
            isolated?.Add(n);
            if(HideInactive && !n.ActiveInHierarchy) forced.Add(n);
        }
        Invalidate();
    }
    public void Isolate(Node node) { isolated=isolated==null?node.Walk().ToHashSet():null; Invalidate(); }
    public void Restore() { forced.Clear(); hidden.Clear(); isolated=null; Invalidate(); }

    protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
    {
        if(program==0) return;
        Draw(false);
        SwapBuffers();
    }

    public Node? Pick(int x,int y)
    {
        if(program==0 || x<0 || y<0 || x>=Width || y>=Height) return null;
        Draw(true);
        var pixel=new byte[4];
        GL.ReadPixels(x,Height-1-y,1,1,PixelFormat.Rgba,PixelType.UnsignedByte,pixel);
        int index=pixel[0]+256*pixel[1]+65536*pixel[2]-1;
        Invalidate();
        return index>=0 && index<picked.Count?picked[index]:null;
    }

    public void Draw(bool picking)
    {
        if(Width==0 || Height==0) return;
        MakeCurrent();
        GL.Viewport(0,0,Width,Height);
        GL.ClearColor(picking?0f:.145f,picking?0f:.176f,picking?0f:.224f,1f);
        GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);
        GL.BindVertexArray(vao);
        GL.UseProgram(program);
        var p=Camera.Position;
        var d=Camera.LookDirection;
        var eye=new Vector3((float)p.X,(float)p.Y,(float)p.Z);
        var forward=Vector3.Normalize(new Vector3((float)d.X,(float)d.Y,(float)d.Z));
        var right=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,forward));
        var up=Vector3.Cross(forward,right);
        float tx=MathF.Tan((float)Camera.FieldOfView*MathF.PI/360);
        float ty=tx*Height/Width;
        float sx=MathF.Sqrt(1+tx*tx),sy=MathF.Sqrt(1+ty*ty);
        var vp=Matrix4x4.CreateLookAtLeftHanded(eye,eye+forward,up)*
            Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(2*MathF.Atan(ty),(float)Width/Height,.025f,50000);
        GL.UniformMatrix4(matrixLocation,1,false,new float[]{
            vp.M11,vp.M12,vp.M13,vp.M14,vp.M21,vp.M22,vp.M23,vp.M24,
            vp.M31,vp.M32,vp.M33,vp.M34,vp.M41,vp.M42,vp.M43,vp.M44});
        GL.Uniform1(lightLocation,(int)Mode);
        GL.Uniform1(exposureLocation,MathF.Pow(2,Exposure));
        GL.Uniform1(pickLocation,0);
        // Unity uses clockwise fronts. Reflected transforms reverse triangle winding.
        bool mirrored=false;
        if(CullBackFaces)
        {
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.FrontFace(FrontFaceDirection.Cw);
        }
        else GL.Disable(EnableCap.CullFace);
        int bound=-1, boundArray=vao;
        Drawn=0;
        picked.Clear();
        bool Visible(Part part)
        {
            if(PreviewNode!=null ? part.Owner!=PreviewNode : IsHidden(part.Owner)) return false;
            var v=part.Center-eye;
            float z=part.Depth=Vector3.Dot(forward,v);
            return z+part.Radius>0 && MathF.Abs(Vector3.Dot(right,v))<=z*tx+part.Radius*sx
                && MathF.Abs(Vector3.Dot(up,v))<=z*ty+part.Radius*sy;
        }
        bool highlight=false;
        void Submit(Part part)
        {
            if(CullBackFaces && mirrored!=part.Mirrored)
            {
                mirrored=part.Mirrored;
                GL.FrontFace(mirrored?FrontFaceDirection.Ccw:FrontFaceDirection.Cw);
            }
            if(boundArray!=part.ArrayId) GL.BindVertexArray(boundArray=part.ArrayId);
            if(bound!=part.Texture) GL.BindTexture(TextureTarget.Texture2D,bound=part.Texture);
            if(picking)
            {
                picked.Add(part.Owner);
                GL.Uniform1(pickLocation,picked.Count);
            }
            bool selected=PreviewNode==null && part.Owner==Selection;
            if(!picking && highlight!=selected)
            {
                highlight=selected;
                GL.Uniform1(pickLocation,highlight?-1:0);
            }
            if(!picking && Mode==Shading.Scene)
            {
                GL.Uniform1(countLocation,part.Lights.Length/12);
                if(part.Lights.Length>0) GL.Uniform4(lightsLocation,part.Lights.Length/4,part.Lights);
            }
            GL.DrawElements(PrimitiveType.Triangles,part.Count,DrawElementsType.UnsignedInt,part.Start*4);
            Drawn++;
        }
        foreach(var part in solid) if(Visible(part)) Submit(part);
        sorted.Clear();
        foreach(var part in alpha) if(Visible(part)) sorted.Add(part);
        sorted.Sort((a,b)=>b.Depth.CompareTo(a.Depth));
        if(!picking)
        {
            GL.Enable(EnableCap.Blend);
            GL.DepthMask(false);
        }
        foreach(var part in sorted) Submit(part);
        GL.DepthMask(true);
        GL.Disable(EnableCap.Blend);
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing && program!=0 && IsHandleCreated)
        {
            MakeCurrent();
            foreach(int texture in textures.Values) GL.DeleteTexture(texture);
            GL.DeleteTexture(white);
            FreeBuffers();
            GL.DeleteProgram(program);
            program=0;
        }
        base.Dispose(disposing);
    }
}
