using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace UnitySceneExporter;

internal readonly record struct Reference(int File, long Id);
internal readonly record struct Entry(int Type, long Start, uint Size);
internal sealed class AssetFile : IDisposable
{
    readonly BinaryReader reader;
    public bool Unity2019 => Version.StartsWith("2019.",StringComparison.Ordinal);
    public static bool KnownLayout(string version) =>
        version.StartsWith("2019.",StringComparison.Ordinal) ||
        version.StartsWith("2022.3.",StringComparison.Ordinal) ||
        version.StartsWith("6000.4.",StringComparison.Ordinal);
    public int MaterialsOffset => Unity2019 ? 64 : Unity6 ? 80 : 68;
    public bool Unity6 => Version.StartsWith("6000.4.",StringComparison.Ordinal);
    public string FilePath { get; }
    public string Version { get; }
    public Dictionary<long, Entry> Entries { get; } = new();
    public List<string> External { get; } = new();

    public static string ReadVersion(string path)
    {
        using var input=new BinaryReader(File.OpenRead(path));
        return ReadHeader(input).Version;
    }

    static (uint Format,long Start,string Version) ReadHeader(BinaryReader reader)
    {
        reader.ReadUInt32();
        reader.ReadUInt32();
        uint format = BinaryPrimitives.ReverseEndianness(reader.ReadUInt32());
        long start = BinaryPrimitives.ReverseEndianness(reader.ReadUInt32());
        if (format < 17 || format > 22 || reader.ReadByte() != 0)
            throw new InvalidDataException("Supported serialized file formats: 17–22, little endian.");
        reader.BaseStream.Position += 3;
        if (format >= 22)
        {
            reader.BaseStream.Position += 12;
            start = BinaryPrimitives.ReverseEndianness(reader.ReadInt64());
            reader.BaseStream.Position += 8;
        }
        return (format,start,CString(reader));
    }

    public AssetFile(string path)
    {
        FilePath = path;
        reader = new BinaryReader(File.OpenRead(path));
        try
        {
            var (format,start,version)=ReadHeader(reader);
            Version=version;
            reader.ReadInt32();
            bool trees = reader.ReadBoolean();
            var types = new int[Count(reader)];
            for (int i = 0; i < types.Length; i++)
            {
                int type = types[i] = reader.ReadInt32();
                reader.ReadByte();
                reader.ReadInt16();
                reader.BaseStream.Position += type == 114 ? 32 : 16;
                if (trees)
                {
                    int nodes = Count(reader), strings = Count(reader, 100000000);
                    reader.BaseStream.Position += (long)nodes * (format >= 19 ? 32 : 24) + strings;
                    if (format >= 21) SkipArray(reader, 4);
                }
            }
            int objects = Count(reader);
            for (int i = 0; i < objects; i++)
            {
                Align(reader);
                long id = reader.ReadInt64();
                long offset = format >= 22 ? reader.ReadInt64() : reader.ReadUInt32();
                uint bytes = reader.ReadUInt32();
                int type = types[reader.ReadInt32()];
                if (start + offset < 0 || start + offset + bytes > reader.BaseStream.Length)
                    throw new InvalidDataException("Invalid object span.");
                Entries.Add(id, new Entry(type, start + offset, bytes));
            }
            int scripts = Count(reader);
            for (int i = 0; i < scripts; i++)
            {
                reader.ReadInt32();
                Align(reader);
                reader.ReadInt64();
            }
            int external = Count(reader);
            for (int i = 0; i < external; i++)
            {
                CString(reader);
                reader.BaseStream.Position += 20;
                External.Add(Path.GetFileName(CString(reader).Replace('\\', '/')));
            }
        }
        catch { reader.Dispose(); throw; }
    }

    public BinaryReader Object(Entry entry)
    {
        reader.BaseStream.Position = entry.Start;
        if (entry.Size > 256 * 1024 * 1024) throw new InvalidDataException("Object exceeds the memory limit.");
        return new BinaryReader(new MemoryStream(reader.ReadBytes(checked((int)entry.Size)), false));
    }

    public static string CString(BinaryReader r)
    {
        var bytes = new List<byte>();
        for (int i = 0; i < 65536; i++)
        {
            byte value = r.ReadByte();
            if (value == 0) return Encoding.UTF8.GetString(bytes.ToArray());
            bytes.Add(value);
        }
        throw new InvalidDataException("Invalid Unity string.");
    }

    public static int Count(BinaryReader r, int max = 5000000)
    {
        int count = r.ReadInt32();
        return count >= 0 && count <= max ? count : throw new InvalidDataException("Invalid Unity array size.");
    }

    public static void SkipArray(BinaryReader r, int itemSize)
    {
        int count = Count(r);
        r.BaseStream.Position += (long)count * itemSize;
    }
    public static void Align(BinaryReader r) => r.BaseStream.Position = (r.BaseStream.Position + 3) & ~3L;
    public static Reference Pointer(BinaryReader r) => new(r.ReadInt32(), r.ReadInt64());
    public static Vector3 Vector(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    public static string String(BinaryReader r)
    {
        string value = Encoding.UTF8.GetString(r.ReadBytes(Count(r, 1000000)));
        Align(r);
        return value;
    }
    public void Dispose() => reader.Dispose();
}

internal sealed class Node
{
    public long Id, Transform, Parent;
    public (string File,long Id)? Controller;
    public HumanJoint? Human;
    public string[]? NativeClips;
    public string Name = "";
    public bool Active = true;
    public bool ActiveInHierarchy = true;
    public Quaternion WorldRotation = Quaternion.Identity;
    public SceneLight? Light;
    public bool Visible;
    public bool ShadowsOnly;
    public Map? BakedMap;
    public System.Windows.Media.Imaging.BitmapSource? Baked;
    public Vector4 LightST;
    public Reference Mesh;
    public long[] Bones = [];
    public bool Posed;
    public bool IsBone;
    public Node[] Skeleton=[];
    public uint[] ShapePaths=[];
    public Node? BoneParent;
    public string Source = "";
    public Clip? Audio;
    public Surface[] Materials = [];
    public int FirstPart, PartCount;
    public IEnumerable<Node> Walk() => new[]{this}.Concat(Children.SelectMany(c=>c.Walk()));
    public Vector3 Position, Scale = Vector3.One;
    public Quaternion Rotation = Quaternion.Identity;
    public Matrix4x4 World;
    public Geometry? Geometry;
    public Geometry? BindGeometry;
    public string? LevelPath;
    // Static batches may assign different lightmap charts or normals to instances.
    public Vector2[]? BatchUV2;
    public Vector3[]? BatchNormals;
    public List<int> Components = new();
    public List<Node> Children = new();
    public override string ToString() => Name + (Components.Contains(82) ? "  [Audio]" : "");
}

internal readonly record struct MorphDelta(int Index,Vector3 Offset);
internal sealed record Morph(string Name,float Weight,MorphDelta[] Deltas,uint Channel=0);
internal sealed record Geometry(string Name, Vector3[] Vertices, Vector2[] UV, int[][] Parts)
{
    public Morph[] Shapes=[];
    public Vector3[] Normals=[];
    public Vector2[] UV2=[];
    public Matrix4x4[] Bind = [];
    public (int Bone,float Weight)[][] Influences = [];

    // The scene pose and the player use the same skinning math in different spaces.
    public void Skin(Matrix4x4[] matrices,Matrix4x4 fallback,Vector3[] positions,Vector3[] normals,Matrix4x4[] normalMatrices,Vector3[]? deformed=null)
    {
        var points=deformed??Vertices;
        bool smooth=normals.Length!=0;
        static Matrix4x4 InverseTranspose(Matrix4x4 m)=>
            Matrix4x4.Invert(m,out var inverse)?Matrix4x4.Transpose(inverse):default;
        var fallbackNormal=smooth?InverseTranspose(fallback):default;
        if(smooth)
            for(int i=0;i<matrices.Length;i++) normalMatrices[i]=InverseTranspose(matrices[i]);
        for(int i=0;i<Vertices.Length;i++)
        {
            Vector3 p=default,n=default;
            float total=0;
            foreach(var (bone,weight) in Influences[i])
            {
                if((uint)bone>=matrices.Length || !(weight>0)) continue;
                p+=Vector3.Transform(points[i],matrices[bone])*weight;
                if(smooth) n+=Vector3.TransformNormal(Normals[i],normalMatrices[bone])*weight;
                total+=weight;
            }
            positions[i]=total>0?p/total:Vector3.Transform(points[i],fallback);
            if(!smooth) continue;
            if(total==0) n=Vector3.TransformNormal(Normals[i],fallbackNormal);
            float length=n.LengthSquared();
            normals[i]=length>1e-16f && float.IsFinite(length)?n/MathF.Sqrt(length):default;
        }
    }
}

internal sealed class SceneData
{
    public List<Node> Roots { get; } = new();
    public string Version = "";
    public int Meshes, MeshErrors;
    public string FirstMeshError = "";

    // Only bridge gaps between two bones from the same skin. Never walk into
    // the containing prefab or turn the common parent of separate rigs into a bone.
    internal static void ConnectJoints(Node[] skin,Dictionary<long,Node> transforms,Func<Node,bool> animator)
    {
        var anchors=skin.ToHashSet();
        var gap=new List<Node>();
        foreach(var start in skin)
        {
            gap.Clear();
            var node=start;
            while(gap.Count<256 && !animator(node) && transforms.TryGetValue(node.Parent,out var parent))
            {
                if(anchors.Contains(parent))
                {
                    if(parent!=start) foreach(var link in gap) link.IsBone=true;
                    break;
                }
                if(animator(parent) || gap.Contains(parent)) break;
                gap.Add(parent);
                node=parent;
            }
        }
    }

    public static SceneData Load(string path,SceneCache? cache=null,long? prefab=null,Action<string>? reportVersion=null)
    {
        using var file = new AssetFile(path);
        reportVersion?.Invoke(file.Version);
        var result = new SceneData { Version = file.Version };
        using var resources = new Resources(Path.GetDirectoryName(path)!,file,cache);
        var only=prefab.HasValue?new PrefabIndex(file).Tree(prefab.Value):null;
        var baked=resources.Lightmaps();
        var avatars=new Dictionary<Node,Reference>();
        var animatorControllers=new Dictionary<Node,Reference>();
        var nodes = new Dictionary<long, Node>();
        foreach (var (id, entry) in file.Entries)
        {
            if (entry.Type != 1 || (only!=null && !only.Contains(id))) continue;
            using var r = file.Object(entry);
            var node = new Node { Id = id, LevelPath=path };
            var refs = new Reference[AssetFile.Count(r, 10000)];
            for (int i = 0; i < refs.Length; i++) refs[i] = AssetFile.Pointer(r);
            r.ReadInt32();
            node.Name = AssetFile.String(r);
            r.ReadUInt16();
            node.Active = r.ReadBoolean();
            foreach (var component in refs)
            {
                if (component.File != 0 || !file.Entries.TryGetValue(component.Id, out var item)) continue;
                node.Components.Add(item.Type);
                if (item.Type is not (4 or 224 or 33 or 23 or 137 or 82 or 108 or 95)) continue;
                using var cr = file.Object(item);
                AssetFile.Pointer(cr);
                if(item.Type==95)
                {
                    if(item.Size<40) continue;
                    cr.BaseStream.Position=16;
                    var avatar=AssetFile.Pointer(cr);
                    var controller=AssetFile.Pointer(cr);
                    if(avatar.Id!=0 && avatar.File>=0 && avatar.File<=file.External.Count) avatars[node]=avatar;
                    animatorControllers[node]=controller;
                    continue;
                }
                if (item.Type == 108)
                {
                    node.Light = SceneLight.Read(cr, !(file.Unity6 || file.Version.StartsWith("2019.1.") || file.Version.StartsWith("2019.2.")));
                    continue;
                }
                if (item.Type == 33) { node.Mesh = AssetFile.Pointer(cr); continue; }
                if (item.Type == 82)
                {
                    cr.BaseStream.Position = file.Unity6 ? 40 : 28;
                    try { node.Audio = resources.Audio(AssetFile.Pointer(cr)); }
                    catch (Exception) { node.Audio = null; }
                    continue;
                }
                if (item.Type is 23 or 137)
                {
                    node.Visible=cr.ReadBoolean();
                    node.ShadowsOnly=cr.ReadByte()==3;
                    cr.BaseStream.Position = file.MaterialsOffset - 36;
                    int lightIndex=cr.ReadUInt16();
                    cr.ReadUInt16();
                    node.LightST=new(cr.ReadSingle(),cr.ReadSingle(),cr.ReadSingle(),cr.ReadSingle());
                    if(lightIndex<baked.Length && baked[lightIndex] is Map lightMap)
                    {
                        node.BakedMap=lightMap;
                        try { node.Baked=resources.Image(lightMap); }
                        catch(Exception ex) { baked[lightIndex]=null; System.Diagnostics.Debug.WriteLine(ex.Message); }
                    }
                    cr.BaseStream.Position=file.MaterialsOffset;
                    int count = AssetFile.Count(cr,4096);
                    node.Materials = new Surface[count];
                    for (int i=0;i<count;i++) node.Materials[i]=resources.Material(AssetFile.Pointer(cr));
                    node.FirstPart=cr.ReadUInt16();
                    node.PartCount=cr.ReadUInt16();
                    if (item.Type==137 && cr.BaseStream.Length>=cr.BaseStream.Position+60)
                    {
                        node.Mesh=SkinReference(file,resources,cr);
                        if(node.Mesh.Id!=0)
                        {
                            int bones=AssetFile.Count(cr,65536);
                            node.Bones=new long[bones];
                            for (int b=0;b<bones;b++) node.Bones[b]=AssetFile.Pointer(cr).Id;
                        }
                    }
                    continue;
                }
                node.Transform = component.Id;
                node.Rotation = new(cr.ReadSingle(), cr.ReadSingle(), cr.ReadSingle(), cr.ReadSingle());
                node.Position = AssetFile.Vector(cr);
                node.Scale = AssetFile.Vector(cr);
                AssetFile.SkipArray(cr, 12);
                node.Parent = AssetFile.Pointer(cr).Id;
            }
            nodes.Add(id, node);
        }

        var transforms = nodes.Values.Where(n => n.Transform != 0).ToDictionary(n => n.Transform);
        var geometries = new Dictionary<Reference, Geometry?>();
        {
            foreach (var node in nodes.Values)
            {
                if (node.Parent != node.Transform && transforms.TryGetValue(node.Parent, out var parent))
                    parent.Children.Add(node);
                else result.Roots.Add(node);
                if (node.Mesh.Id == 0) continue;
                if (!geometries.TryGetValue(node.Mesh, out var geo))
                {
                    try
                    {
                        var owner = resources.Owner(file,node.Mesh);
                        if (!owner.Entries.TryGetValue(node.Mesh.Id, out var entry) || entry.Type != 43)
                            throw new InvalidDataException("Missing mesh reference.");
                        var key=(owner.FilePath,node.Mesh.Id);
                        if(cache==null || !cache.Meshes.TryGetValue(key,out geo))
                        {
                            using var mesh = owner.Object(entry);
                            geo = ReadMesh(mesh, Path.GetDirectoryName(path)!,owner);
                            // Keep the source skin only. Posed vertices and batch slices are per instance.
                            if(cache!=null && node.PartCount==0) cache.Meshes[key]=geo;
                        }
                    }
                    catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException or OverflowException or NotSupportedException)
                    {
                        result.FirstMeshError = result.FirstMeshError.Length == 0 ? ex.Message : result.FirstMeshError;
                        geo = null;
                    }
                    geometries.Add(node.Mesh, geo);
                }
                node.Source = node.Mesh.File==0 ? Path.GetFileName(path) : file.External.ElementAtOrDefault(node.Mesh.File-1) ?? "?";
                node.Geometry = geo;
                if (geo != null) result.Meshes++; else result.MeshErrors++;
            }
        }
        foreach (var root in result.Roots) SetWorld(root, Matrix4x4.Identity, Quaternion.Identity, true, 0);
        var batches=new Dictionary<int,List<Geometry>>();
        // Static batching stores world-space vertices shared by many renderers.
        foreach (var node in nodes.Values.Where(n=>n.PartCount>0))
        {
            if (node.Geometry is not Geometry batch || !Matrix4x4.Invert(node.World,out var inverse)) continue;
            var remap=new Dictionary<int,int>();
            var positions=new List<Vector3>();
            var uv=new List<Vector2>();
            var uv2=new List<Vector2>();
            var normals=new List<Vector3>();
            var normalMatrix=Matrix4x4.Transpose(node.World);
            int Local(int old)
            {
                if (remap.TryGetValue(old,out int index)) return index;
                index=positions.Count;
                positions.Add(Vector3.Transform(batch.Vertices[old],inverse));
                if (batch.UV.Length>0) uv.Add(batch.UV[old]);
                if(batch.UV2.Length>0) uv2.Add(batch.UV2[old]);
                if(batch.Normals.Length>0)
                {
                    var normal=Vector3.TransformNormal(batch.Normals[old],normalMatrix);
                    normals.Add(normal.LengthSquared()>1e-12f?Vector3.Normalize(normal):Vector3.Zero);
                }
                remap.Add(old,index);
                return index;
            }
            var parts=batch.Parts.Skip(node.FirstPart).Take(node.PartCount)
                .Select(indices=>indices.Select(Local).ToArray()).ToArray();
            // Inverting the batch transform introduces small floating-point errors.
            // Hash only exact streams, then verify every local vertex before reuse.
            var hash=new HashCode();
            hash.Add(positions.Count);
            foreach(var coord in uv) hash.Add(coord);
            foreach(var part in parts)
            {
                hash.Add(part.Length);
                foreach(int index in part) hash.Add(index);
            }
            int key=hash.ToHashCode();
            if(!batches.TryGetValue(key,out var candidates)) batches[key]=candidates=[];
            bool Same(Geometry other)
            {
                if(other.Vertices.Length!=positions.Count || other.Parts.Length!=parts.Length ||
                   !other.UV.SequenceEqual(uv)) return false;
                for(int i=0;i<parts.Length;i++)
                    if(!other.Parts[i].AsSpan().SequenceEqual(parts[i])) return false;
                for(int i=0;i<positions.Count;i++)
                    if(!(Vector3.DistanceSquared(other.Vertices[i],positions[i])<=1e-8f)) return false;
                return true;
            }
            var shared=candidates.FirstOrDefault(Same);
            if(shared==null)
            {
                shared=new Geometry(batch.Name,positions.ToArray(),uv.ToArray(),parts){Normals=normals.ToArray(),UV2=uv2.ToArray()};
                candidates.Add(shared);
            }
            if(!shared.UV2.SequenceEqual(uv2)) node.BatchUV2=uv2.ToArray();
            if(!shared.Normals.SequenceEqual(normals)) node.BatchNormals=normals.ToArray();
            node.Geometry=shared;
            node.FirstPart=node.PartCount=0;
        }
        // Weightless helper joints may belong to the same BN_ chain as a weighted bone.
        var joints=new Queue<Node>();
        void MarkBone(Node joint)
        {
            if (joint.IsBone) return;
            joint.IsBone=true;
            joints.Enqueue(joint);
        }
        foreach (var id in nodes.Values.SelectMany(n=>n.Bones))
            if (transforms.TryGetValue(id,out var joint)) MarkBone(joint);
        bool NamedJoint(Node n)=>n.Name.StartsWith("BN_",StringComparison.OrdinalIgnoreCase) ||
            n.Name.StartsWith("lnk_",StringComparison.OrdinalIgnoreCase) ||
            n.Name.StartsWith("ptLnk_",StringComparison.OrdinalIgnoreCase);
        while (joints.TryDequeue(out var joint))
        {
            if (!NamedJoint(joint)) continue;
            if (transforms.TryGetValue(joint.Parent,out var parent) && NamedJoint(parent)) MarkBone(parent);
            foreach (var child in joint.Children.Where(NamedJoint)) MarkBone(child);
        }
        foreach (var node in nodes.Values.Where(n=>n.Bones.Length>0))
        {
            if (node.Geometry is not Geometry g || g.Bind.Length!=node.Bones.Length ||
                g.Influences.Length!=g.Vertices.Length || !Matrix4x4.Invert(node.World,out var inverse)) continue;
            var matrices=new Matrix4x4[node.Bones.Length];
            for (int i=0;i<matrices.Length;i++)
                matrices[i]=transforms.TryGetValue(node.Bones[i],out var bone)
                    ? Matrix4x4.Transpose(g.Bind[i])*bone.World*inverse : Matrix4x4.Identity;
            var vertices=new Vector3[g.Vertices.Length];
            var normals=g.Normals.Length==vertices.Length?new Vector3[vertices.Length]:[];
            g.Skin(matrices,Matrix4x4.Identity,vertices,normals,normals.Length>0?new Matrix4x4[matrices.Length]:[]);
            // Bake displacement vectors in the same pose as the base mesh, without translation.
            MorphDelta PoseDelta(MorphDelta d)
            {
                var offset=Vector3.Zero;
                float sum=0;
                foreach(var (index,weight) in g.Influences[d.Index])
                {
                    if(index<0 || index>=matrices.Length || weight<=0) continue;
                    offset+=Vector3.TransformNormal(d.Offset,matrices[index])*weight;
                    sum+=weight;
                }
                return sum>0?new(d.Index,offset/sum):d;
            }
            if(g.Shapes.Length>0)
            {
                var paths=new List<uint>();
                var current=node;
                string pathName=current.Name;
                for(int depth=0;depth<256;depth++)
                {
                    if(animatorControllers.ContainsKey(current)) { if(current==node) paths.Add(0); break; }
                    paths.Add(MainWindow.PathId(pathName));
                    if(!transforms.TryGetValue(current.Parent,out current)) break;
                    pathName=current.Name+"/"+pathName;
                }
                node.ShapePaths=paths.ToArray();
            }
            node.BindGeometry=g;
            node.Geometry=g with {Vertices=vertices,Normals=normals,
                Shapes=g.Shapes.Select(s=>s with {Deltas=s.Deltas.Select(PoseDelta).ToArray()}).ToArray()};
            node.Posed=true;
            if (node.Bones.Any(id=>!transforms.ContainsKey(id))) continue;
            node.Skeleton=node.Bones.Select(id=>transforms[id]).ToArray();
        }
        foreach(var mesh in nodes.Values.Where(n=>n.Skeleton.Length>0))
            ConnectJoints(mesh.Skeleton,transforms,animatorControllers.ContainsKey);
        foreach(var joint in nodes.Values.Where(n=>n.IsBone))
            if(transforms.TryGetValue(joint.Parent,out var parent) && parent.IsBone)
                joint.BoneParent=parent;
        var controllers=new Dictionary<Reference,string[]>();
        foreach(var mesh in nodes.Values.Where(x=>x.Skeleton.Length>0))
        {
            var anchor=mesh;
            int depth=0;
            while(++depth<=256 && !animatorControllers.ContainsKey(anchor) && transforms.TryGetValue(anchor.Parent,out var parent) && parent!=anchor)
                anchor=parent;
            if(!animatorControllers.TryGetValue(anchor,out var key) || key.Id==0 ||
                key.File<0 || key.File>file.External.Count) continue;
            mesh.Controller=((key.File==0?Path.GetFileName(path):file.External[key.File-1]).ToUpperInvariant(),key.Id);
            if(!controllers.TryGetValue(key,out var refs))
            {
                controllers[key]=[];
                try
                {
                    var src=resources.Owner(file,key);
                    if(!src.Entries.TryGetValue(key.Id,out var entry) || entry.Type!=91) continue;
                    refs=controllers[key]=MainWindow.ControllerClips(src,entry)
                        .Select(p=>p.File+"#"+p.Id).ToArray();
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
                { continue; }
            }
            mesh.NativeClips=refs;
        }
        var avatarCache=new Dictionary<Reference,Dictionary<uint,HumanJoint>>();
        foreach(var (anchor,ptr) in avatars)
        {
            if(!avatarCache.TryGetValue(ptr,out var jointsByPath))
            {
                avatarCache[ptr]=[];
                try
                {
                    var src=resources.Owner(file,ptr);
                    if(!src.Entries.TryGetValue(ptr.Id,out var entry) || entry.Type!=90) continue;
                    using var reader=src.Object(entry);
                    avatarCache[ptr]=jointsByPath=HumanJoint.Read(reader);
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
                { continue; }
            }
            if(jointsByPath.Count==0) continue;
            void Bind(Node bone,string relative)
            {
                if(jointsByPath.TryGetValue(MainWindow.PathId(relative),out var human)) bone.Human=human;
                foreach(var child in bone.Children)
                    if(!avatars.ContainsKey(child)) Bind(child,relative+"/"+child.Name);
            }
            foreach(var child in anchor.Children) Bind(child,child.Name);
        }
        return result;
    }

    static void SetWorld(Node node, Matrix4x4 parent, Quaternion rotation, bool active, int depth)
    {
        if (depth > 256) throw new InvalidDataException("Hierarchy is too deep.");
        node.ActiveInHierarchy = active && node.Active;
        node.WorldRotation = rotation * node.Rotation;
        node.World = Matrix4x4.CreateScale(node.Scale) * Matrix4x4.CreateFromQuaternion(node.Rotation)
            * Matrix4x4.CreateTranslation(node.Position) * parent;
        foreach (var child in node.Children) SetWorld(child, node.World, node.WorldRotation, node.ActiveInHierarchy, depth + 1);
    }

    internal static Reference SkinReference(AssetFile file,Resources resources,BinaryReader cr)
    {
        long start=cr.BaseStream.Position;
        foreach (int padding in new[]{52,48,56,60,64,68,72})
        {
            if (start+padding+12>cr.BaseStream.Length) break;
            cr.BaseStream.Position=start+padding;
            var candidate=AssetFile.Pointer(cr);
            if (candidate.Id<=0 || candidate.File<0 || candidate.File>file.External.Count) continue;
            var owner=resources.Owner(file,candidate);
            if (!owner.Entries.TryGetValue(candidate.Id,out var meshEntry) || meshEntry.Type!=43) continue;
            return candidate;
        }
        return default;
    }

    internal static Geometry ReadMesh(BinaryReader r, string directory,AssetFile owner)
    {
        string name = AssetFile.String(r);
        var sub = new (uint First, uint Count, int Topology, uint Base)[AssetFile.Count(r, 10000)];
        for (int i = 0; i < sub.Length; i++)
        {
            sub[i] = (r.ReadUInt32(), r.ReadUInt32(), r.ReadInt32(), r.ReadUInt32());
            r.BaseStream.Position += 32;
        }
        var deltas=new MorphDelta[AssetFile.Count(r)];
        for(int i=0;i<deltas.Length;i++)
        {
            var offset=AssetFile.Vector(r);
            r.BaseStream.Position+=24; // normal and tangent deltas
            deltas[i]=new(r.ReadInt32(),offset);
        }
        var frames=new (int Start,int Size)[AssetFile.Count(r)];
        for(int i=0;i<frames.Length;i++)
        {
            frames[i]=(r.ReadInt32(),r.ReadInt32());
            r.BaseStream.Position+=4;
        }
        int shapeChannels = AssetFile.Count(r);
        var channelsByFrame=new string?[frames.Length];
        var channelIds=new uint[frames.Length];
        for (int i = 0; i < shapeChannels; i++)
        {
            string channel=AssetFile.String(r);
            uint hash=r.ReadUInt32();
            if(hash==0) hash=MainWindow.PathId(channel);
            int first=r.ReadInt32(), count=r.ReadInt32();
            if(first<0 || count<0 || first>frames.Length-count) continue;
            for(int j=0;j<count;j++)
            {
                channelsByFrame[first+j]=count==1?channel:$"{channel}_{j+1}";
                channelIds[first+j]=hash;
            }
        }
        var weights=new float[AssetFile.Count(r)];
        for(int i=0;i<weights.Length;i++) weights[i]=r.ReadSingle();
        Geometry AttachShapes(Geometry mesh)
        {
            if(frames.Length==0) return mesh;
            var shapes=new List<Morph>();
            for(int i=0;i<frames.Length;i++)
            {
                var (start,size)=frames[i];
                if(channelsByFrame[i] is not string key || start<0 || size<0 || start>deltas.Length-size) continue;
                var dataSlice=deltas.AsSpan(start,size).ToArray();
                if(dataSlice.Any(d=>(uint)d.Index>=mesh.Vertices.Length || !float.IsFinite(d.Offset.LengthSquared()))) continue;
                shapes.Add(new(key,i<weights.Length && float.IsFinite(weights[i])?weights[i]:100,dataSlice,channelIds[i]));
            }
            mesh.Shapes=shapes.ToArray();
            return mesh;
        }
        var bind=new Matrix4x4[AssetFile.Count(r,65536)];
        float F()=>r.ReadSingle();
        for (int i=0;i<bind.Length;i++)
            bind[i]=new Matrix4x4(F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F(),F());
        AssetFile.SkipArray(r, 4);
        r.ReadUInt32();
        AssetFile.SkipArray(r, 24);
        AssetFile.SkipArray(r, 4);
        r.BaseStream.Position += 4;
        int indexFormat = r.ReadInt32();
        if (indexFormat is not (0 or 1)) throw new InvalidDataException($"Invalid index format in {name}.");
        byte[] index = r.ReadBytes(AssetFile.Count(r, 128 * 1024 * 1024));
        AssetFile.Align(r);
        int vertices = AssetFile.Count(r);
        int channelCount = AssetFile.Count(r, 32);
        var channels = new (byte Stream, byte Offset, byte Format, int Dim)[channelCount];
        int[] stride = new int[16];
        for (int i = 0; i < channels.Length; i++)
        {
            var c = (r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte() & 15);
            channels[i] = c;
            if (c.Item4 == 0) continue;
            int width = c.Item3 is 0 or 10 or 11 ? 4 : c.Item3 is 1 or 4 or 5 or 8 or 9 ? 2 : 1;
            stride[c.Item1] = Math.Max(stride[c.Item1], c.Item2 + c.Item4 * width);
        }
        byte[] data = r.ReadBytes(AssetFile.Count(r, 256 * 1024 * 1024));
        if (vertices==0 && index.Length==0)
        {
            AssetFile.Align(r);
            return AttachShapes(Compressed(r,name,sub));
        }
        if (data.Length == 0 && vertices > 0) data = ReadStream(r, directory,owner);
        if (vertices == 0 || channelCount == 0 || channels[0].Dim < 3 || index.Length == 0 || data.Length == 0)
            throw new NotSupportedException($"Mesh {name} has unsupported geometry ({vertices} vertices, {channelCount} channels, {index.Length} index bytes).");
        int[] streamStart = new int[stride.Length];
        for (int i = 1; i < stride.Length; i++)
            streamStart[i] = checked((streamStart[i - 1] + stride[i - 1] * vertices + 15) & ~15);
        float Component(int channel, int vertex, int axis)
        {
            var c = channels[channel];
            int offset = streamStart[c.Stream] + stride[c.Stream] * vertex + c.Offset;
            return c.Format switch
            {
                0 => BitConverter.ToSingle(data, offset + axis * 4),
                1 => (float)BitConverter.ToHalf(data, offset + axis * 2),
                2 => data[offset+axis]/255f,
                4 => BitConverter.ToUInt16(data,offset+axis*2)/65535f,
                6 or 7 => data[offset+axis],
                8 or 9 => BitConverter.ToUInt16(data,offset+axis*2),
                10 or 11 => BitConverter.ToInt32(data,offset+axis*4),
                _ => throw new NotSupportedException($"Unsupported vertex format {c.Format} in {name}.")
            };
        }

        var positions = new Vector3[vertices];
        bool hasUv = channelCount > 4 && channels[4].Dim >= 2 && channels[4].Format <= 1;
        var uv = hasUv ? new Vector2[vertices] : Array.Empty<Vector2>();
        for (int i = 0; i < vertices; i++)
        {
            positions[i] = new(Component(0, i, 0), Component(0, i, 1), Component(0, i, 2));
            if (hasUv) uv[i] = new(Component(4, i, 0), Component(4, i, 1));
        }

        var parts = new int[sub.Length][];
        int size = indexFormat == 0 ? 2 : 4;
        for (int i = 0; i < sub.Length; i++)
        {
            var part = sub[i];
            if (part.Topology != 0) { parts[i] = Array.Empty<int>(); continue; }
            if (part.Count % 3 != 0 || (ulong)part.First + (ulong)part.Count * (uint)size > (ulong)index.Length)
                throw new InvalidDataException($"Invalid triangle indices in {name}.");
            parts[i] = new int[part.Count];
            for (int j = 0; j < part.Count; j++)
            {
                int offset = checked((int)part.First + j * size);
                uint v = size == 2 ? BitConverter.ToUInt16(index, offset) : BitConverter.ToUInt32(index, offset);
                if ((ulong)v + part.Base >= (ulong)vertices) throw new InvalidDataException($"Out-of-range vertex in {name}.");
                parts[i][j] = (int)(v + part.Base);
            }
        }
        var geometry=new Geometry(name,positions,uv,parts) { Bind=bind };
        if(channelCount>1 && channels[1].Dim>=3 && channels[1].Format<=1)
            geometry.Normals=Enumerable.Range(0,vertices).Select(i=>new Vector3(Component(1,i,0),Component(1,i,1),Component(1,i,2))).ToArray();
        if(channelCount>5 && channels[5].Dim>=2 && channels[5].Format<=1)
            geometry.UV2=Enumerable.Range(0,vertices).Select(i=>new Vector2(Component(5,i,0),Component(5,i,1))).ToArray();
        if (bind.Length>0 && channelCount>=14 && channels[13].Dim>0 && (channels[12].Dim>0 || channels[13].Dim==1))
        {
            int dim=channels[12].Dim==0?1:Math.Min(channels[12].Dim,channels[13].Dim);
            geometry.Influences=new (int,float)[vertices][];
            for (int i=0;i<vertices;i++)
            {
                geometry.Influences[i]=new (int,float)[dim];
                for (int j=0;j<dim;j++)
                    geometry.Influences[i][j]=((int)Component(13,i,j),channels[12].Dim==0?1:Component(12,i,j));
            }
        }
        return AttachShapes(geometry);
    }
    static Geometry Compressed(BinaryReader r,string name,(uint First,uint Count,int Topology,uint Base)[] sub)
    {
        double[] Packed(bool floating)
        {
            int count=AssetFile.Count(r,15000000);
            float range=floating?r.ReadSingle():1;
            float start=floating?r.ReadSingle():0;
            byte[] raw=r.ReadBytes(AssetFile.Count(r,67108864));
            AssetFile.Align(r);
            int bits=r.ReadByte();
            AssetFile.Align(r);
            if (bits>32 || (long)count*bits>raw.Length*8L) throw new InvalidDataException("Invalid compressed mesh data");
            ulong mask=(1UL<<bits)-1;
            double factor=floating && bits!=0?range/(double)mask:1;
            var values=new double[count];
            ulong buffer=0;
            int available=0,offset=0;
            for (int i=0;i<count;i++)
            {
                while (available<bits)
                {
                    buffer|=(ulong)raw[offset++]<<available;
                    available+=8;
                }
                values[i]=start+(buffer&mask)*factor;
                buffer>>=bits;
                available-=bits;
            }
            return values;
        }
        var xyz=Packed(true);
        var uv=Packed(true);
        Packed(true); // normals
        Packed(true); // tangents
        Packed(false); // weights
        Packed(false); // normal signs
        Packed(false); // tangent signs
        Packed(true); // colors
        Packed(false); // bone indices
        var indices=Packed(false);
        if (xyz.Length==0 || indices.Length==0) throw new InvalidDataException("Empty mesh "+name);
        var positions=new Vector3[xyz.Length/3];
        var coords=new Vector2[positions.Length];
        for (int i=0;i<positions.Length;i++)
        {
            positions[i]=new((float)xyz[i*3],(float)xyz[i*3+1],(float)xyz[i*3+2]);
            if (uv.Length>=2*positions.Length) coords[i]=new((float)uv[i*2],(float)uv[i*2+1]);
        }
        var parts=new List<int[]>();
        foreach (var part in sub)
        {
            var triangles=indices.AsSpan((int)part.First/2,(int)part.Count).ToArray().Select(v=>checked((int)(v+part.Base))).ToArray();
            if (triangles.Any(v=>v>=positions.Length)) throw new InvalidDataException("Invalid compressed triangles");
            parts.Add(triangles);
        }
        return new Geometry(name,positions,coords,parts.ToArray());
    }

    static byte[] ReadStream(BinaryReader r, string directory,AssetFile owner)
    {
        // Unity 6000.4 appends LOD metadata after StreamingInfo.
        long end = r.BaseStream.Length;
        int header = owner.Unity2019 ? 8 : 12;
        long minimum = Math.Max(header, r.BaseStream.Position);
        for (long position = (end - 4) & ~3L; position >= minimum; position -= 4)
        {
            r.BaseStream.Position = position;
            int length = r.ReadInt32();
            long tail=end-((position+4+length+3)&~3L);
            if (length<=4 || length>512 || tail<0 || (!owner.Unity6 && tail!=0)) continue;
            string name = Path.GetFileName(Encoding.UTF8.GetString(r.ReadBytes(length)).Replace('\\', '/'));
            if (!name.EndsWith(".resS", StringComparison.OrdinalIgnoreCase)) continue;
            r.BaseStream.Position = position - header;
            ulong offset = owner.Unity2019 ? r.ReadUInt32() : r.ReadUInt64();
            uint size = r.ReadUInt32();
            string path = Path.Combine(directory, name);
            if (size == 0 || size > 256 * 1024 * 1024 || !File.Exists(path)) continue;
            using var stream = File.OpenRead(path);
            if (offset > (ulong)stream.Length || size > (ulong)stream.Length - offset) continue;
            stream.Position = (long)offset;
            byte[] data = new byte[size];
            stream.ReadExactly(data);
            return data;
        }
        return Array.Empty<byte>();
    }
}
