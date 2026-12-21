using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL4;

namespace UnitySceneExporter;

internal sealed partial class SceneView : GLControl
{
    const string VertexShader = """
        #version 330 core
        layout(location=0) in vec3 position;
        layout(location=1) in vec2 uv;
        layout(location=2) in vec2 light;
        layout(location=3) in vec2 original;
        layout(location=4) in vec3 vertexNormal;
        out vec2 lightUV;
        out vec2 rawUV;
        out vec3 modelNormal;
        uniform mat4 viewProjection;
        out vec2 tex;
        out vec3 world;
        void main() {
            world=position;
            lightUV=light;
            rawUV=original;
            modelNormal=vertexNormal;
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
        uniform mat3 viewAxes;
        uniform vec4 fog;
        uniform int lightCount;
        uniform vec4 lights[24];
        uniform float exposure;
        uniform bool ignoreAlpha;

        vec3 illumination(vec3 normal,vec3 view,float power,out vec3 shine) {
            shine=vec3(0);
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
                float ndl=max(0.0,dot(normal,toward));
                result+=radiance.rgb*attenuation*ndl;
                shine+=radiance.rgb*attenuation*ndl*pow(max(0.0,dot(normal,normalize(view+toward))),power);
            }
            return result;
        }
        uniform sampler2D normalTex, maskTex, aoTex, roughTex, emissionTex, bakedTex;
        uniform vec4 uvST[5];
        uniform int flags;
        uniform vec4 factors;
        uniform vec3 emission;
        uniform vec3 eyePos;
        in vec2 lightUV;
        in vec2 rawUV;
        in vec3 modelNormal;

        vec2 uvFor(int i) {
            vec2 coord=rawUV*uvST[i].xy+uvST[i].zw;
            return vec2(coord.x,1.0-coord.y);
        }
        vec3 mappedNormal(vec3 n) {
            vec2 coord=uvFor(0);
            vec3 dp1=dFdx(world),dp2=dFdy(world);
            vec2 uv1=dFdx(coord),uv2=dFdy(coord);
            float det=uv1.x*uv2.y-uv1.y*uv2.x;
            if(abs(det)<1e-12) return n;
            vec3 t=(dp1*uv2.y-dp2*uv1.y)*sign(det);
            vec3 b=(dp1*uv2.x-dp2*uv1.x)*sign(det);
            vec4 value=texture(normalTex,coord);
            vec2 xy=(vec2(value.r*value.a,value.g)*2.0-1.0)*factors.z;
            float z=sqrt(max(0.001,1.0-dot(xy,xy)));
            return normalize(normalize(t)*xy.x+normalize(b)*xy.y+n*z);
        }

        vec3 shade(vec3 rgb,vec3 n) {
            vec3 view=normalize(eyePos-world);
            if(dot(view,n)<0.0) n=-n;
            if((flags&1)!=0) n=mappedNormal(n);
            float metal=factors.x,rough=factors.y,ao=1.0;
            if((flags&2)!=0) {
                vec4 packedMap=texture(maskTex,uvFor(1));
                metal=packedMap.r;
                rough=(flags&128)!=0?packedMap.g:1.0-packedMap.a;
                if((flags&64)!=0) ao=packedMap.g;
            }
            if((flags&4)!=0) ao=texture(aoTex,uvFor(2)).g;
            if((flags&8)!=0) {
                rough=texture(roughTex,uvFor(3)).r;
                if((flags&256)!=0) rough=1.0-rough;
            }
            ao=mix(1.0,ao,factors.w);
            vec3 glow=emission;
            if((flags&16)!=0) glow*=pow(texture(emissionTex,uvFor(4)).rgb,vec3(2.2));
            vec3 l=normalize(vec3(1,2,1));
            float power=mix(160.0,4.0,rough);
            vec3 shine=vec3(pow(max(0.0,dot(n,normalize(view+l))),power));
            vec3 light=vec3(0.22+0.78*max(dot(l,n),0.0));
            if(lit==2) light=illumination(n,view,power,shine);
            if(lit==2 && (flags&32)!=0) {
                vec3 baked=texture(bakedTex,clamp(lightUV,vec2(0.001),vec2(0.999))).rgb;
                if((flags&512)!=0) baked=baked*baked/max(vec3(0.001),1.0-baked*baked);
                light+=baked;
            }
            vec3 albedo=pow(rgb,vec3(2.2));
            vec3 f0=mix(vec3(0.04),albedo,metal);
            vec3 hdr=albedo*(1.0-0.7*metal)*light*ao+f0*shine*(1.0-rough)*3.0+glow;
            if(lit==2) { hdr*=exposure; hdr=hdr/(1.0+hdr); }
            return pow(max(vec3(0),hdr),vec3(1.0/2.2));
        }
        void main() {
            if(pick==-2) { color=vec4(0.15,0.96,1.0,1.0); return; }
            if(lit==6 && pick<=0) {
                color=gl_FrontFacing?vec4(0.12,0.32,0.96,1.0):vec4(0.96,0.10,0.08,1.0);
                return;
            }
            vec4 base=texture(diffuse,tex);
            if(ignoreAlpha) base.a=1.0;
            if(lit!=6 && base.a<0.03) discard;
            if(pick>0) {
                color=vec4(vec3(pick&255,(pick>>8)&255,(pick>>16)&255)/255.0,1.0);
                return;
            }
            vec3 geo=normalize(cross(dFdx(world),dFdy(world)));
            vec3 surface=dot(modelNormal,modelNormal)>0.001?normalize(modelNormal):(gl_FrontFacing?-geo:geo);
            if(lit==1 || lit==2) base.rgb=shade(base.rgb,surface);
            if(lit==3) base.rgb=vec3(0.52,0.78,0.93);
            if(lit==4 || lit==5) {
                vec3 n=surface;
                if(lit==5) base.rgb=0.5+0.5*n;
                else {
                    vec3 v=viewAxes*n;
                    if(v.z<0.0) v=-v;
                    float key=max(0.0,dot(v,normalize(vec3(-0.45,0.75,0.55))));
                    float rim=pow(1.0-clamp(v.z,0.0,1.0),3.0);
                    float shine=pow(max(0.0,dot(v,normalize(vec3(-0.23,0.40,0.89)))),32.0);
                    base.rgb=vec3(0.20,0.23,0.29)+key*vec3(0.62,0.60,0.55)
                             +vec3(0.35)*shine+rim*vec3(0.24,0.34,0.46);
                }
            }
            if(fog.w>0.0 && (lit==1 || lit==2)) {
                float depth=length(world-fog.xyz)/fog.w;
                base.rgb=mix(base.rgb,vec3(0.145,0.176,0.224),1.0-exp(-depth*depth));
            }
            if(pick<0) base.rgb=mix(base.rgb,vec3(0.20,0.65,1.0),0.23);
            color=base;
        }
        """;

    sealed record Part(Node Owner,int Start,int Count,int Texture,Vector3 Center,float Radius)
    {
        public int ArrayId,BakedId;
        public Surface? Source;
        public Detail? Material;
        public float Depth;
        public readonly bool Mirrored = Owner.World.GetDeterminant() < 0;
        public float[] Lights=[];
    }

    readonly List<Part> solid=new(), alpha=new(), sorted=new();
    readonly Dictionary<BitmapSource,int> textures=new();
    readonly Dictionary<Node,Rect3D> bounds=new();
    readonly List<Node> picked=new();
    internal float FogDistance;
    int fogLocation;
    internal bool HideInactive;
    internal Node? PreviewNode,Selection;
    readonly HashSet<Node> hidden=new();
    HashSet<Node>? isolated;
    int program,vao,vbo,ebo,white,matrixLocation,pickLocation,lightLocation,opaqueLocation;
    int countLocation,lightsLocation,exposureLocation;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Shading Mode { get; set; }
    internal bool CullBackFaces;
    public float Exposure;
    public int ActiveLights {get; private set;}
    public int Drawn {get; private set;}
    public string Device => GL.GetString(StringName.Renderer);
    public PerspectiveCamera Camera {get;}=new() {FieldOfView=65,NearPlaneDistance=.015,FarPlaneDistance=50000};

    readonly Dictionary<Node,(int vao,int vbo,int ebo)> buffers=new();
    void NewBuffers(Node root)
    {
        vao=GL.GenVertexArray();
        GL.BindVertexArray(vao);
        vbo=GL.GenBuffer();
        ebo=GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);
        GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,48,0);
        GL.VertexAttribPointer(1,2,VertexAttribPointerType.Float,false,48,12);
        GL.EnableVertexAttribArray(0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2,2,VertexAttribPointerType.Float,false,48,20);
        GL.VertexAttribPointer(3,2,VertexAttribPointerType.Float,false,48,28);
        GL.VertexAttribPointer(4,3,VertexAttribPointerType.Float,false,48,36);
        for(int i=2;i<=4;i++) GL.EnableVertexAttribArray(i);
        buffers.Add(root,(vao,vbo,ebo));
    }
    void FreeBuffers()
    {
        EndMotion();
        if(lineArray!=0) { GL.DeleteVertexArray(lineArray); GL.DeleteBuffer(lineBuffer); lineArray=lineBuffer=0; }
        skinRanges.Clear();
        foreach(var b in buffers.Values)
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
        opaqueLocation=GL.GetUniformLocation(program,"ignoreAlpha");
        fogLocation=GL.GetUniformLocation(program,"fog");
        axesLocation=GL.GetUniformLocation(program,"viewAxes");
        InitFiltering();
        InitMaterialShader();
        lightLocation=GL.GetUniformLocation(program,"lit");
        countLocation=GL.GetUniformLocation(program,"lightCount");
        lightsLocation=GL.GetUniformLocation(program,"lights[0]");
        exposureLocation=GL.GetUniformLocation(program,"exposure");
        white=Upload(1,1,new byte[]{160,145,128,255});
        GL.Enable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Dither);
        GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);
    }

    int Upload(int width,int height,byte[] pixels)
    {
        int id=GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D,id);
        GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba8,width,height,0,PixelFormat.Bgra,PixelType.UnsignedByte,pixels);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.LinearMipmapLinear);
        ApplyFilter();
        return id;
    }

    int Texture(BitmapSource? image)
    {
        if(image==null) return white;
        if(textures.TryGetValue(image,out int texture)) return texture;
        var pixels=System.Buffers.ArrayPool<byte>.Shared.Rent(image.PixelWidth*image.PixelHeight*4);
        try
        {
            image.CopyPixels(pixels,image.PixelWidth*4,0);
            return textures[image]=Upload(image.PixelWidth,image.PixelHeight,pixels);
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(pixels); }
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
        var lamps=Lamp.Collect(scene);
        foreach(var root in scene.Roots) Append(root,lamps);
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
        var visible=root.Walk().Where(n=>n.Visible);
        var images=visible.SelectMany(n=>n.Materials).Distinct().SelectMany(m=>m.Details.Values.Cast<BitmapSource?>().Append(m.Preview))
            .Concat(visible.Select(n=>n.Baked));
        foreach(var image in images.Distinct())
        {
            if(image==null || textures.ContainsKey(image)) continue;
            MakeCurrent();
            Texture(image);
            if(timer.ElapsedMilliseconds<20) continue;
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(IsDisposed) return;
            timer.Restart();
        }
        MakeCurrent();
        Append(root,lamps);
        for(int i=0;i<existing.Length;i++) existing[i].Lights=lighting[i];
        Invalidate();
    }

    void Append(Node root,Lamp[] lamps)
    {
        NewBuffers(root);
        int firstSolid=solid.Count;
        ActiveLights=lamps.Length;
        var details=new Dictionary<Surface,Detail>();
        var vertices=new List<float>();
        var indices=new List<int>();
        foreach(var node in root.Walk())
        {
            if(!node.Visible || node.Geometry is not Geometry g) continue;
            var normals=node.BatchNormals??g.Normals;
            var secondary=node.BatchUV2??g.UV2;
            Matrix4x4.Invert(node.World,out var inverse);
            var transpose=Matrix4x4.Transpose(inverse);
            var box=Rect3D.Empty;
            int firstVertex=vertices.Count/12;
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
                        local=vertices.Count/12;
                        remap.Add(index,local);
                        var v=Vector3.Transform(g.Vertices[index],node.World);
                        min=Vector3.Min(min,v);
                        max=Vector3.Max(max,v);
                        var uv=g.UV.Length==0?Vector2.Zero:g.UV[index];
                        var original=uv;
                        var lm=secondary.Length>index?secondary[index]:uv;
                        var st=node.LightST;
                        var normal=normals.Length>index?Vector3.TransformNormal(normals[index],transpose):Vector3.Zero;
                        if(map!=null) uv=uv*map.Scale+map.Offset;
                        vertices.Add(v.X);
                        vertices.Add(v.Y);
                        vertices.Add(v.Z);
                        vertices.Add(uv.X);
                        vertices.Add(1-uv.Y);
                        vertices.Add(lm.X*st.X+st.Z);
                        vertices.Add(1-(lm.Y*st.Y+st.W));
                        vertices.Add(original.X);
                        vertices.Add(original.Y);
                        vertices.Add(normal.X);
                        vertices.Add(normal.Y);
                        vertices.Add(normal.Z);
                    }
                    indices.Add(local);
                }
                box.Union(new Point3D(min.X,min.Y,min.Z));
                box.Union(new Point3D(max.X,max.Y,max.Z));
                var list=surface?.Transparent==true?alpha:solid;
                var part=new Part(node,start,indices.Count-start,Texture(surface?.Preview),(min+max)/2,(max-min).Length()/2);
                if(surface!=null)
                {
                    if(!details.TryGetValue(surface,out var detail)) details[surface]=detail=MakeDetail(surface);
                    part.Material=detail;
                    part.Source=surface;
                }
                if(node.Baked!=null) part.BakedId=Texture(node.Baked);
                part.ArrayId=vao;
                part.Lights=Lamp.SelectFor(lamps,part.Center,part.Radius);
                list.Add(part);
            }
            if(!box.IsEmpty) bounds[node]=box;
            if(node.Skeleton.Length>0 && vertices.Count/12>firstVertex)
                skinRanges[node]=(vbo,firstVertex);
        }
        // Keep existing coplanar faces in their original draw order on append.
        solid.Sort(firstSolid,solid.Count-firstSolid,Comparer<Part>.Create((a,b)=>a.Texture.CompareTo(b.Texture)));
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

    void Render(bool picking,int width,int height)
    {
        GL.Viewport(0,0,width,height);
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
        float ty=tx*height/width;
        float sx=MathF.Sqrt(1+tx*tx),sy=MathF.Sqrt(1+ty*ty);
        var vp=Matrix4x4.CreateLookAtLeftHanded(eye,eye+forward,up)*
            Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(2*MathF.Atan(ty),(float)width/height,.025f,50000);
        GL.UniformMatrix4(matrixLocation,1,false,new float[]{
            vp.M11,vp.M12,vp.M13,vp.M14,vp.M21,vp.M22,vp.M23,vp.M24,
            vp.M31,vp.M32,vp.M33,vp.M34,vp.M41,vp.M42,vp.M43,vp.M44});
        GL.Uniform4(fogLocation,eye.X,eye.Y,eye.Z,FogDistance);
        GL.Uniform3(eyeLoc,eye.X,eye.Y,eye.Z);
        GL.Uniform1(lightLocation,(int)Mode);
        if(Mode==Shading.MatCap)
            GL.UniformMatrix3(axesLocation,1,false,new float[]{
                right.X,up.X,-forward.X,right.Y,up.Y,-forward.Y,right.Z,up.Z,-forward.Z});
        bool wire=!picking && Mode==Shading.Wireframe;
        if(wire) GL.PolygonMode(TriangleFace.FrontAndBack,PolygonMode.Line);
        GL.Uniform1(exposureLocation,MathF.Pow(2,Exposure));
        GL.Uniform1(pickLocation,0);
        // Unity uses clockwise fronts. Reflected transforms reverse triangle winding.
        bool mirrored=false;
        GL.FrontFace(FrontFaceDirection.Cw);
        if(CullBackFaces && Mode!=Shading.FaceOrientation)
        {
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
        }
        else GL.Disable(EnableCap.CullFace);
        int bound=-1, boundArray=vao;
        Drawn=0;
        picked.Clear();
        bool Visible(Part part)
        {
            if(PreviewNode!=null ? part.Owner!=PreviewNode : OutsideMotion(part.Owner) || IsHidden(part.Owner)) return false;
            var v=part.Center-eye;
            float z=part.Depth=Vector3.Dot(forward,v);
            if(animated.ContainsKey(part.Owner)) return true;
            return z+part.Radius>0 && MathF.Abs(Vector3.Dot(right,v))<=z*tx+part.Radius*sx
                && MathF.Abs(Vector3.Dot(up,v))<=z*ty+part.Radius*sy;
        }
        bool highlight=false,opaque=false;
        GL.Uniform1(opaqueLocation,0);
        Part? previous=null;
        void Submit(Part part)
        {
            bool forceOpaque=part.Source?.IgnoreAlpha==true;
            if(opaque!=forceOpaque)
            {
                opaque=forceOpaque;
                GL.Uniform1(opaqueLocation,opaque?1:0);
            }
            if((CullBackFaces || Mode is Shading.Normals or Shading.FaceOrientation) && mirrored!=part.Mirrored)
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
            if(!picking && (Mode==Shading.Lit || Mode==Shading.Scene) &&
                (previous==null || previous.Material!=part.Material || previous.BakedId!=part.BakedId))
            {
                BindMaterial(part);
                previous=part;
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
        foreach(var part in alpha) if(Visible(part))
        {
            if(Mode==Shading.FaceOrientation || part.Source?.IgnoreAlpha==true) Submit(part);
            else sorted.Add(part);
        }
        sorted.Sort((a,b)=>b.Depth.CompareTo(a.Depth));
        if(!picking)
        {
            GL.Enable(EnableCap.Blend);
            GL.DepthMask(false);
        }
        foreach(var part in sorted) Submit(part);
        if(wire) GL.PolygonMode(TriangleFace.FrontAndBack,PolygonMode.Fill);
        GL.DepthMask(true);
        GL.Disable(EnableCap.Blend);
        if(!picking && ShowBones && animated.Count>0) DrawBones();
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing && program!=0 && IsHandleCreated)
        {
            MakeCurrent();
            foreach(int texture in textures.Values) GL.DeleteTexture(texture);
            msTarget?.Dispose();
            GL.DeleteTexture(white);
            FreeBuffers();
            GL.DeleteProgram(program);
            program=0;
        }
        base.Dispose(disposing);
    }
}
