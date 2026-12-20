using System;
using System.Linq;
using System.Numerics;
using OpenTK.Graphics.OpenGL4;

namespace UnitySceneExporter;

internal sealed partial class SceneView
{
    internal bool MaterialMaps=true, BakedLighting=true;
    int flagsLoc, factorsLoc, emissionLoc, eyeLoc, uvLoc;
    sealed class Detail
    {
        internal readonly int[] Textures=new int[5];
        internal readonly float[] Transform=new float[20];
        internal int Flags;
        internal Vector3 Glow;
        internal Vector4 Factors;
    }
    void InitMaterialShader()
    {
        GL.UseProgram(program);
        string[] names=["normalTex","maskTex","aoTex","roughTex","emissionTex","bakedTex"];
        for(int i=0;i<names.Length;i++) GL.Uniform1(GL.GetUniformLocation(program,names[i]),i+1);
        flagsLoc=GL.GetUniformLocation(program,"flags");
        factorsLoc=GL.GetUniformLocation(program,"factors");
        emissionLoc=GL.GetUniformLocation(program,"emission");
        eyeLoc=GL.GetUniformLocation(program,"eyePos");
        uvLoc=GL.GetUniformLocation(program,"uvST[0]");
    }
    Detail MakeDetail(Surface s)
    {
        var d=new Detail();
        Map?[] maps=[s.Normal,s.Mask,s.Occlusion,s.Rough,s.Emissive];
        for(int i=0;i<maps.Length;i++)
        {
            if(maps[i] is not Map m || !s.Details.TryGetValue(m.Slot,out var image)) continue;
            d.Textures[i]=Texture(image);
            d.Flags|=1<<i;
            d.Transform[4*i]=m.Scale.X; d.Transform[4*i+1]=m.Scale.Y;
            d.Transform[4*i+2]=m.Offset.X; d.Transform[4*i+3]=m.Offset.Y;
            d.Flags|=m.Slot switch { "_MaskMap"=>64,"_MetallicRoughnessMap"=>128,"_Smoothness" or "_SmoothnessMap"=>256,_=>0 };
        }
        float Value(string key,float fallback)=>s.Scalars.TryGetValue(key,out float f) && float.IsFinite(f)?f:fallback;
        d.Factors=new(Math.Clamp(Value("_Metallic",0),0,1),
            Math.Clamp(Value("_Roughness",1-Value("_Smoothness",Value("_Glossiness",.5f))),0,1),
            Math.Clamp(Value("_BumpScale",Value("_NormalScale",1)),0,4),
            Math.Clamp(Value("_OcclusionStrength",1),0,1));
        // Unity can retain the tint even when the emissive variant is off.
        if(s.Emissive==null && !s.EmissionEnabled) return d;
        if(!s.Colors.TryGetValue("_EmissiveColor",out d.Glow))
            s.Colors.TryGetValue("_EmissionColor",out d.Glow);
        if(d.Glow==Vector3.Zero && s.Emissive?.Slot=="_EmissiveTex") d.Glow=Vector3.One;
        d.Glow=Vector3.Clamp(d.Glow,Vector3.Zero,new Vector3(100));
        return d;
    }

    void BindMaterial(Part p)
    {
        var d=MaterialMaps?p.Material:null;
        bool baked=Mode==Shading.Scene && BakedLighting && p.BakedId!=0;
        GL.Uniform1(flagsLoc,(d?.Flags??0) | (baked?32:0) | (baked && p.Owner.BakedMap?.Format==24?512:0));
        var f=d?.Factors??new Vector4(0,1,1,1);
        GL.Uniform4(factorsLoc,f.X,f.Y,f.Z,f.W);
        var glow=d?.Glow??Vector3.Zero;
        GL.Uniform3(emissionLoc,glow.X,glow.Y,glow.Z);
        if(d!=null && d.Flags!=0)
        {
            GL.Uniform4(uvLoc,5,d.Transform);
            for(int i=0;i<5;i++)
                if(d.Textures[i]!=0)
                {
                    GL.ActiveTexture(TextureUnit.Texture1+i);
                    GL.BindTexture(TextureTarget.Texture2D,d.Textures[i]);
                }
        }
        if(baked)
        {
            GL.ActiveTexture(TextureUnit.Texture6);
            GL.BindTexture(TextureTarget.Texture2D,p.BakedId);
        }
        GL.ActiveTexture(TextureUnit.Texture0);
    }
}
