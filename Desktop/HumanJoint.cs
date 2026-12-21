using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;

namespace UnitySceneExporter;

// Animator muscle bindings 42..136. Each axis stores its binding id or -1.
internal sealed record HumanJoint(int[] Channels,Quaternion Pre,Quaternion Post,Vector3 Sign,Vector3 Min,Vector3 Max)
{
    public Quaternion Evaluate(Vector3 value)
    {
        var angle=Sign*(Vector3.Max(value,Vector3.Zero)*Max-Vector3.Min(value,Vector3.Zero)*Min);
        return Quaternion.Normalize(Pre*Quaternion.CreateFromYawPitchRoll(angle.Y,angle.X,angle.Z)*Quaternion.Conjugate(Post));
    }

    static int[] ChannelsFor(int bone)
    {
        int[] Axes(int z,int y=-1,int x=-1)=>[x,y,z];
        if(bone>=25)
        {
            int finger=(bone-25)/3,part=(bone-25)%3,id=97+finger*4;
            return part==0?Axes(id,id+1):Axes(id+part+1);
        }
        int leg=63+(bone%2==0?8:0),arm=79+bone%2*9;
        return bone switch {
            >=7 and <=11 => Axes(42+(bone-7)*3,43+(bone-7)*3,44+(bone-7)*3),
            >=22 and <=24 => Axes(57+(bone-22)*2,58+(bone-22)*2),
            1 or 2 => Axes(leg,leg+1,leg+2),
            3 or 4 => Axes(leg+3,-1,leg+4),
            5 or 6 => Axes(leg+5,-1,leg+6),
            20 => Axes(70),21 => Axes(78),
            12 or 13 => Axes(arm,arm+1),
            14 or 15 => Axes(arm+2,arm+3,arm+4),
            16 or 17 => Axes(arm+5,-1,arm+6),
            18 or 19 => Axes(arm+7,arm+8),
            _=>Axes(-1)
        };
    }

    public static Dictionary<uint,HumanJoint> Read(BinaryReader r)
    {
        AssetFile.String(r);
        r.ReadUInt32();
        int Count()=>AssetFile.Count(r,65536);
        int[] Indices()=>Enumerable.Range(0,Count()).Select(_=>r.ReadInt32()).ToArray();
        Quaternion Q()
        {
            var q=new Quaternion(AssetFile.Vector(r),r.ReadSingle());
            if(!(q.LengthSquared() is >0.5f and <1.5f)) throw new InvalidDataException();
            return Quaternion.Normalize(q);
        }
        AssetFile.SkipArray(r,8);
        var ids=Indices();
        AssetFile.SkipArray(r,76);
        AssetFile.SkipArray(r,40);
        AssetFile.SkipArray(r,40);
        AssetFile.SkipArray(r,4);
        r.BaseStream.Position+=40;
        int n=Count();
        if(n==0) return [];
        var axes=new int[n];
        for(int i=0;i<n;i++){r.ReadInt32();axes[i]=r.ReadInt32();}
        AssetFile.SkipArray(r,4);
        var limits=new HumanJoint[Count()];
        for(int i=0;i<limits.Length;i++)
        {
            var pre=Q();var post=Q();
            var sign=AssetFile.Vector(r);var min=AssetFile.Vector(r);var max=AssetFile.Vector(r);
            if(!float.IsFinite(sign.LengthSquared()+min.LengthSquared()+max.LengthSquared())) throw new InvalidDataException();
            limits[i]=new([],pre,post,sign,min,max);
            r.BaseStream.Position+=8;
        }
        AssetFile.SkipArray(r,40);
        var left=Indices();var right=Indices();var body=Indices();
        AssetFile.SkipArray(r,4);
        r.BaseStream.Position+=36;
        var mapping=Indices();
        var result=new Dictionary<uint,HumanJoint>();
        void Map(int[] bones,int first,int count)
        {
            for(int i=0;i<Math.Min(count,bones.Length);i++)
            {
                int j=bones[i];
                if(i+first==0 || (uint)j>=n || (uint)j>=mapping.Length ||
                    (uint)mapping[j]>=ids.Length || (uint)axes[j]>=limits.Length) continue;
                result[(uint)ids[mapping[j]]]=limits[axes[j]] with {Channels=ChannelsFor(first+i)};
            }
        }
        Map(body,0,25);Map(left,25,15);Map(right,40,15);
        return result;
    }
}
