using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Numerics;

namespace UnitySceneExporter;

internal sealed class MotionClip
{
    internal const int MaxBytes=256*1024*1024;
    readonly record struct Key(float Time,float A,float B,float C,float Value);
    readonly record struct Track(uint Path,int Attribute,int First);
    readonly List<Track> tracks=[];
    readonly Dictionary<(uint Path,uint Channel),int> morphs=new();
    readonly Dictionary<int,int> muscles=[];
    readonly List<Key>[] curves;
    readonly float[] dense,constants;
    readonly int width,frames;
    readonly float first,begin;
    public readonly float Rate,Duration;

    // Same serialized Generic clip layout and channel order as the Blender exporter.
    public MotionClip(AnimationSource source)
    {
        if(source.Size is <1400 or >MaxBytes) throw new InvalidDataException();
        using var stream=File.OpenRead(source.Path);
        stream.Position=source.Start;
        if(source.Size>stream.Length-stream.Position) throw new EndOfStreamException();
        using var r=new BinaryReader(new MemoryStream(new BinaryReader(stream).ReadBytes((int)source.Size)));
        AssetFile.String(r);
        var s=r.BaseStream;
        long start=s.Position;
        s.Position=start+64;
        long table=start+r.ReadUInt32()-320;
        if(table<=start+1332 || table>=s.Length) throw new InvalidDataException();
        s.Position=table;
        int count=AssetFile.Count(r,16384),channels=0;
        for(int i=0;i<count;i++)
        {
            uint path=r.ReadUInt32();
            int attr=r.ReadInt32();
            s.Position+=12;
            int type=r.ReadInt32();
            int custom=r.ReadByte();
            s.Position+=3;
            if(!source.ShapesOnly && type==95 && custom==8 && attr is >=42 and <=136) muscles[attr]=channels;
            if(type==4 && attr is <1 or >4) throw new NotSupportedException();
            if(type==137 && custom==20) morphs[(path,(uint)attr)]=channels;
            if(!source.ShapesOnly && type==4 && (!source.RotationsOnly || attr is 2 or 4)) tracks.Add(new(path,attr,channels));
            channels+=type!=4?1:attr==2?4:3;
        }
        s.Position=start+1328;
        long end=start+1332+4L*r.ReadUInt32();
        if(end>table) throw new InvalidDataException();
        s.Position=end;
        // Unity 6 packs continuous and discrete streamed counts into two ushorts.
        // Discrete bindings still consume indices in the same frame records.
        uint packed=r.ReadUInt32();
        int streamed=(int)(packed&65535)+(int)(packed>>16);
        if(streamed>channels) throw new InvalidDataException();
        curves=new List<Key>[streamed];
        for(int i=0;i<curves.Length;i++) curves[i]=[];
        frames=AssetFile.Count(r,200000);
        width=AssetFile.Count(r,channels);
        Rate=r.ReadSingle();
        begin=r.ReadSingle();
        float[] ReadValues(long expected)
        {
            int length=AssetFile.Count(r,16777216);
            if(length!=expected || s.Position+4L*length>table) throw new InvalidDataException();
            var values=new float[length];
            for(int i=0;i<length;i++) values[i]=r.ReadSingle();
            return values;
        }
        dense=ReadValues((long)frames*width);
        constants=ReadValues(channels-curves.Length-width);
        first=r.ReadSingle();
        Duration=r.ReadSingle()-first;
        if(!(Rate>=1 && Rate<=240 && Duration>0 && Duration<=600) || (width>0 && frames==0))
            throw new InvalidDataException();
        var keep=source.ShapesOnly?morphs.Values.ToHashSet():null;
        s.Position=start+1332;
        while(s.Position<end)
        {
            float t=r.ReadSingle();
            int keys=AssetFile.Count(r,curves.Length);
            if(s.Position+20L*keys>end) throw new InvalidDataException();
            for(int j=0;j<keys;j++)
            {
                int index=AssetFile.Count(r,curves.Length-1);
                if(keep!=null && !keep.Contains(index)) { s.Position+=16; continue; }
                curves[index].Add(new(t,r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
            }
        }
        for(int i=0;i<curves.Length;i++)
            if(curves[i].Count==0 && (keep==null || keep.Contains(i))) throw new InvalidDataException();
    }

    float Sample(int index,float time)
    {
        if(index<curves.Length)
        {
            var c=curves[index];
            int lo=0,hi=c.Count;
            while(hi-lo>1)
            {
                int mid=(hi+lo)/2;
                if(c[mid].Time<=time+1e-6f) lo=mid; else hi=mid;
            }
            var k=c[lo];
            if(lo==c.Count-1 || k.Time < -1e20f || !float.IsFinite(k.C)) return k.Value;
            float dt=Math.Max(0,time-k.Time);
            return ((k.A*dt+k.B)*dt+k.C)*dt+k.Value;
        }
        index-=curves.Length;
        if(index>=width) return constants[index-width];
        float f=Math.Clamp((time-begin)*Rate,0,frames-1);
        int frame=(int)f;
        float a=dense[frame*width+index],b=dense[Math.Min(frame+1,frames-1)*width+index];
        return a+(b-a)*(f-frame);
    }

    bool xyz;
    static Quaternion Euler(Vector3 degrees,bool xyz)
    {
        var v=degrees*(MathF.PI/180);
        return xyz ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ,v.Z)*
            Quaternion.CreateFromAxisAngle(Vector3.UnitY,v.Y)*Quaternion.CreateFromAxisAngle(Vector3.UnitX,v.X)
            : Quaternion.CreateFromYawPitchRoll(v.Y,v.X,v.Z);
    }

    // Player bindings omit rotation order. Choose once for the whole skeleton,
    // never independently per limb, mesh or frame.
    public void ChooseOrder(Dictionary<uint,Node?> paths)
    {
        float gain=0;
        foreach(var track in tracks)
        {
            if(track.Attribute!=4 || paths.GetValueOrDefault(track.Path) is not Node bone) continue;
            foreach(float t in new[]{first,first+Duration*.5f,first+Duration})
            {
                int i=track.First;
                var angles=new Vector3(Sample(i,t),Sample(i+1,t),Sample(i+2,t));
                float Fit(bool order)=>MathF.Abs(Quaternion.Dot(bone.Rotation,Euler(angles,order)));
                gain+=Fit(true)-Fit(false);
            }
        }
        xyz=gain>.05f;
    }

    public sealed class Pose
    {
        sealed class Joint(Node node)
        {
            public Node Bone=node;
            public int P=-1,Q=-1,E=-1,S=-1;
            public Matrix4x4 Base,World;
            public Joint? Parent;
            public int[]? Muscle;
        }
        readonly List<Joint> joints=[];
        readonly Joint[] skin;
        readonly Matrix4x4[] matrices;
        readonly MotionClip clip;
        readonly Node owner;
        readonly Geometry mesh;
        readonly List<(int Index,Morph[] Frames)> shapes=[];
        readonly Vector3[]? deformed;
        public int ShapeCount=>shapes.Count;
        public float MaxShapeWeight {get;private set;}
        readonly Matrix4x4[] normalMatrices;
        public readonly Vector3[] Positions,Normals;
        public readonly Vector3[] Lines;
        public Pose(MotionClip motion,Node n,Dictionary<uint,Node?> paths)
        {
            clip=motion; owner=n; mesh=n.BindGeometry!;
            foreach(var group in mesh.Shapes.GroupBy(s=>s.Channel))
            {
                foreach(var path in owner.ShapePaths)
                {
                    if(!motion.morphs.TryGetValue((path,group.Key),out int index)) continue;
                    var frames=group.Where(f=>f.Weight>0).OrderBy(f=>f.Weight).ToArray();
                    if(frames.Length>0) shapes.Add((index,frames));
                    break;
                }
            }
            if(shapes.Count>0) deformed=new Vector3[mesh.Vertices.Length];
            var lookup=new Dictionary<Node,Joint>();
            Joint Get(Node b)
            {
                if(lookup.TryGetValue(b,out var existing)) return existing;
                var j=new Joint(b);
                lookup.Add(b,j);
                if(motion.muscles.Count>0 && b.Human is {} human)
                {
                    var indices=human.Channels.Select(c=>motion.muscles.GetValueOrDefault(c,-1)).ToArray();
                    if(indices.Any(i=>i>=0)) j.Muscle=indices;
                }
                if(b.BoneParent!=null) j.Parent=Get(b.BoneParent);
                else
                {
                    if(!Matrix4x4.Invert(Local(b.Position,b.Rotation,b.Scale),out var inv)) throw new InvalidDataException();
                    j.Base=inv*b.World;
                }
                joints.Add(j);
                return j;
            }
            skin=n.Skeleton.Select(Get).ToArray();
            foreach(var t in motion.tracks)
                if(paths.TryGetValue(t.Path,out var b) && b!=null && lookup.TryGetValue(b,out var j))
                {
                    if(t.Attribute==1) j.P=t.First;
                    if(t.Attribute==2) j.Q=t.First;
                    if(t.Attribute==4) j.E=t.First;
                    if(t.Attribute==3) j.S=t.First;
                }
            matrices=new Matrix4x4[skin.Length];
            Positions=new Vector3[mesh.Vertices.Length];
            Normals=mesh.Normals.Length==Positions.Length?new Vector3[Positions.Length]:[];
            normalMatrices=Normals.Length>0?new Matrix4x4[skin.Length]:[];
            Lines=new Vector3[2*joints.Count(j=>j.Parent!=null)];
        }
        static Matrix4x4 Local(Vector3 p,Quaternion q,Vector3 s)=>
            Matrix4x4.CreateScale(s)*Matrix4x4.CreateFromQuaternion(q)*Matrix4x4.CreateTranslation(p);
        public void Update(float seconds)
        {
            float t=clip.first+seconds;
            Vector3 V(int i)=>new(clip.Sample(i,t),clip.Sample(i+1,t),clip.Sample(i+2,t));
            int line=0;
            foreach(var j in joints)
            {
                var b=j.Bone;
                var q=j.Q<0?b.Rotation:new Quaternion(V(j.Q),clip.Sample(j.Q+3,t));
                if(j.E>=0 && j.Q<0)
                    q=Euler(V(j.E),clip.xyz);
                if(j.Muscle is {} indices && j.Q<0 && j.E<0)
                {
                    float M(int axis)=>indices[axis]<0?0:clip.Sample(indices[axis],t);
                    q=b.Human!.Evaluate(new(M(0),M(1),M(2)));
                }
                var local=Local(j.P<0?b.Position:V(j.P),q.LengthSquared()>1e-10f?Quaternion.Normalize(q):b.Rotation,j.S<0?b.Scale:V(j.S));
                j.World=local*(j.Parent?.World??j.Base);
                if(!float.IsFinite(j.World.Translation.LengthSquared())) throw new InvalidDataException();
                if(j.Parent!=null)
                {
                    Lines[line++]=j.Parent.World.Translation;
                    Lines[line++]=j.World.Translation;
                }
            }
            for(int i=0;i<skin.Length;i++) matrices[i]=Matrix4x4.Transpose(mesh.Bind[i])*skin[i].World;
            if(deformed!=null)
            {
                mesh.Vertices.CopyTo(deformed,0);
                MaxShapeWeight=0;
                foreach(var (index,frames) in shapes)
                {
                    float value=clip.Sample(index,t);
                    if(!float.IsFinite(value)) continue;
                    MaxShapeWeight=Math.Max(MaxShapeWeight,Math.Abs(value));
                    // Unity in-between frames are absolute deltas from the same basis.
                    int hi=0;
                    while(hi+1<frames.Length && frames[hi].Weight<value) hi++;
                    float lower=hi==0?0:frames[hi-1].Weight;
                    if(frames[hi].Weight<=lower) continue;
                    float a=(value-lower)/(frames[hi].Weight-lower);
                    if(hi>0) Add(frames[hi-1],1-a);
                    Add(frames[hi],a);
                }
                void Add(Morph shape,float factor)
                {
                    if(factor==0) return;
                    foreach(var d in shape.Deltas) deformed[d.Index]+=d.Offset*factor;
                }
            }
            mesh.Skin(matrices,owner.World,Positions,Normals,normalMatrices,deformed);
        }
    }
}
