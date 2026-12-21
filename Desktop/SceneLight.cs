using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;

namespace UnitySceneExporter;

internal enum LightKind { Spot, Directional, Point, Rectangle, Disc }
internal enum Shading { Unlit, Lit, Scene, Wireframe, MatCap, Normals, FaceOrientation }

internal sealed record SceneLight(LightKind Kind, bool Enabled, Vector3 Color,
    float Intensity, float Range, float Angle, float InnerAngle)
{
    public static SceneLight? Read(BinaryReader reader, bool hasShape)
    {
        bool enabled = reader.ReadBoolean();
        AssetFile.Align(reader);
        var kind = (LightKind)reader.ReadInt32();
        if (hasShape) reader.ReadInt32(); // Legacy shape
        var color = AssetFile.Vector(reader);
        reader.ReadSingle(); // Alpha
        float intensity = reader.ReadSingle();
        float range = reader.ReadSingle();
        float angle = reader.ReadSingle();
        float inner = reader.ReadSingle();
        if (!Enum.IsDefined(kind) || !float.IsFinite(color.LengthSquared()) ||
            !float.IsFinite(intensity + range + angle + inner)) return null;
        return new(kind, enabled, color, intensity, range, angle, inner);
    }
}

internal sealed record Lamp(SceneLight Source, Vector3 Position, Vector3 Direction)
{
    public static Lamp[] Collect(SceneData scene) =>
        scene.Roots.SelectMany(root => root.Walk())
            .Where(n => n.ActiveInHierarchy && n.Light is { Enabled:true, Intensity:>0 })
            .Select(n => new Lamp(n.Light!, n.World.Translation, Vector3.Transform(Vector3.UnitZ,n.WorldRotation)))
            .ToArray();

    // Rank once per draw range. Only the eight strongest overlapping lights reach the GPU.
    public static float[] SelectFor(Lamp[] lamps,Vector3 center,float radius)
    {
        Span<float> scores = stackalloc float[8];
        Span<int> indices = stackalloc int[8];
        int count=0;
        for(int i=0;i<lamps.Length;i++)
        {
            var lamp=lamps[i];
            var source=lamp.Source;
            float score=source.Intensity*source.Color.Length();
            if(source.Kind!=LightKind.Directional)
            {
                var delta=center-lamp.Position;
                float distance=delta.Length();
                if(source.Range<=0 || distance>=source.Range+radius) continue;
                if(source.Kind==LightKind.Spot && distance>radius)
                {
                    float halfAngle=source.Angle*MathF.PI/360+MathF.Asin(radius/distance);
                    if(Vector3.Dot(delta,lamp.Direction)<distance*MathF.Cos(halfAngle)) continue;
                }
                float ratio=distance/source.Range;
                score/=1+25*ratio*ratio;
            }
            int slot=count;
            while(slot>0 && scores[slot-1]<score) slot--;
            if(slot>=8) continue;
            for(int j=Math.Min(7,count);j>slot;j--)
            {
                scores[j]=scores[j-1];
                indices[j]=indices[j-1];
            }
            scores[slot]=score;
            indices[slot]=i;
            count=Math.Min(8,count+1);
        }
        var values=new float[count*12];
        int offset=0;
        void Pack(Vector3 v,float w)
        {
            values[offset++]=v.X;
            values[offset++]=v.Y;
            values[offset++]=v.Z;
            values[offset++]=w;
        }
        for(int i=0;i<count;i++)
        {
            var lamp=lamps[indices[i]];
            var source=lamp.Source;
            Pack(lamp.Position,source.Kind==LightKind.Directional ? -1 : source.Range);
            Pack(lamp.Direction,source.Kind==LightKind.Spot ? MathF.Cos(source.Angle*MathF.PI/360) : -2);
            Pack(source.Color*source.Intensity,MathF.Cos(source.InnerAngle*MathF.PI/360));
        }
        return values;
    }
}
