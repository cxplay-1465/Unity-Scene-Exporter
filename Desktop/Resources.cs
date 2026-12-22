using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AssetRipper.TextureDecoder.Bc;
using AssetRipper.TextureDecoder.Rgb.Formats;
using static UnitySceneExporter.AssetFile;

namespace UnitySceneExporter;

internal record Clip(string Name, string Path, long Offset, long Size);
internal record Map(string Slot, string Name, int Width, int Height, int Format, Vector2 Scale, Vector2 Offset,
    string Path, long Start, int Size)
{
    public BitmapSource Decode(bool preview,SceneCache? cache=null,bool opaque=false)
    {
        int w = Width, h = Height;
        long start = Start;
        int remaining = Size;
        if (w < 1 || h < 1 || w > 16384 || h > 16384) throw new InvalidDataException("Invalid dimensions");
        int Bytes() => Format switch
        {
            1 => w*h,
            10 => ((w+3)/4)*((h+3)/4)*8,
            12 or 24 or 25 or 27 => ((w+3)/4)*((h+3)/4)*16,
            4 or 14 => w*h*4,
            _ => throw new NotSupportedException($"Texture format {Format}")
        };
        while (preview && Math.Max(w,h)>(cache?.Limit??1024) && remaining >= Bytes()*1.25)
        {
            int length = Bytes();
            remaining -= length;
            start += length;
            w = Math.Max(1,w/2);
            h = Math.Max(1,h/2);
        }
        if (Bytes()>remaining || Bytes()>268435456) throw new InvalidDataException("Invalid mip size");
        using var stream = File.OpenRead(Path);
        stream.Position = start;
        byte[] raw = new byte[Bytes()];
        stream.ReadExactly(raw);
        byte[] bgra;
        switch (Format)
        {
            case 1:
                bgra = new byte[w*h*4];
                for (int i=0;i<raw.Length;i++)
                {
                    bgra[4*i]=bgra[4*i+1]=bgra[4*i+2]=255;
                    bgra[4*i+3]=raw[i];
                }
                break;
            case 10: Bc1.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            case 12: Bc3.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            case 27: Bc5.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            case 24:
                // Preserve HDR range in the 8-bit preview using a reversible tone curve.
                if((long)w*h>16777216) throw new InvalidDataException("HDR image exceeds the decode limit.");
                Bc6h.Decompress<ColorRGBA<float>,float>(raw,w,h,false,out byte[] hdr);
                bgra=new byte[w*h*4];
                for(int p=0;p<w*h;p++)
                {
                    for(int c=0;c<3;c++)
                    {
                        float value=Math.Max(0,BitConverter.ToSingle(hdr,p*16+(2-c)*4));
                        bgra[4*p+c]=(byte)MathF.Round(255*MathF.Sqrt(value/(1+value)));
                    }
                    bgra[4*p+3]=255;
                }
                break;
            case 25: Bc7.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            default:
                bgra = raw;
                if (Format==4)
                    for (int i=0;i<raw.Length;i+=4) (raw[i],raw[i+2])=(raw[i+2],raw[i]);
                break;
        }
        // FBX importers can infer transparency from the image even without an alpha link.
        if(opaque) for(int i=3;i<bgra.Length;i+=4) bgra[i]=255;
        // Flip in place before freezing. A TransformedBitmap also retains its source.
        int stride=w*4;
        var row=new byte[stride];
        for(int y=0;y<h/2;y++)
        {
            int top=y*stride,bottom=(h-1-y)*stride;
            Buffer.BlockCopy(bgra,top,row,0,stride);
            Buffer.BlockCopy(bgra,bottom,bgra,top,stride);
            Buffer.BlockCopy(row,0,bgra,bottom,stride);
        }
        var key=(w,h,cache==null?"":Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bgra)));
        if(cache!=null && cache.Pixels.TryGetValue(key,out var existing)) return existing;
        var image = BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bgra,stride);
        image.Freeze();
        if(cache!=null)
        {
            cache.Pixels[key]=image;
            byte min=255;
            for(int i=3;i<bgra.Length && min>0;i+=4) min=Math.Min(min,bgra[i]);
            cache.Alpha[image]=min;
        }
        return image;
    }
}

internal class Surface
{
    public string Name = "Default";
    public List<Map> Maps = new();
    public List<string> Settings = new();
    public Map? Base => Maps.FirstOrDefault(m=>m.Slot is "_BaseMap" or "_MainTex" or "_BaseColorMap") ?? Maps.FirstOrDefault();
    public BitmapSource? Preview;
    public bool Transparent, IgnoreAlpha;
    public Dictionary<string,float> Scalars=new();
    public Dictionary<string,Vector3> Colors=new();
    public bool EmissionEnabled;
    public Dictionary<string,BitmapSource> Details=new();
    public Map? Find(params string[] slots)=>Maps.FirstOrDefault(m=>slots.Contains(m.Slot));
    public Map? Normal=>Find("_BumpMap","_NormalMap","_Normal","_Normals");
    public Map? Mask=>Find("_MaskMap","_MetallicGlossMap","_MetallicMap","_MetallicRoughnessMap");
    public Map? Occlusion=>Find("_OcclusionMap","_AOMap","_AmbientOcclusionMap");
    public Map? Rough=>Find("_RoughnessMap","_Smoothness","_SmoothnessMap");
    public Map? Emissive=>Find("_EmissionMap","_EmissiveTex","_EmissiveColorMap","_EmissionTex");
}

internal sealed class Resources(string directory, AssetFile scene, SceneCache? shared=null) : IDisposable
{
    readonly Dictionary<string,AssetFile> files = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Reference,Surface> materials = new();
    readonly SceneCache cache=shared??new();

    public AssetFile Owner(AssetFile source,Reference reference)
    {
        if (reference.File==0) return source;
        string name = source.External[reference.File-1];
        if (!files.TryGetValue(name,out var asset))
        {
            string path = Path.Combine(directory,name);
            if (!File.Exists(path)) path = Path.Combine(directory,"Resources",name);
            files[name] = asset = new AssetFile(path);
        }
        return asset;
    }

    public Clip? Audio(Reference reference)
    {
        if (reference.Id==0) return null;
        var owner = Owner(scene,reference);
        using var r = owner.Object(owner.Entries[reference.Id]);
        string name = AssetFile.String(r);
        r.BaseStream.Position += 32;
        string path = Path.GetFileName(AssetFile.String(r));
        return new Clip(name,Path.Combine(directory,path),r.ReadInt64(),r.ReadInt64());
    }

    internal Map ReadTexture(AssetFile asset,Entry entry,BinaryReader t,string name,string slot,Vector2 scale,Vector2 offset)
    {
        t.BaseStream.Position += asset.Unity6 ? 4 : 8;
        int width=t.ReadInt32(), height=t.ReadInt32();
        t.BaseStream.Position += asset.Unity2019 ? 4 : 8;
        int format=t.ReadInt32();
        // 2021.3 has the platform blob but no extra mip-limit group fields.
        t.BaseStream.Position += asset.Unity2019 || asset.Version.StartsWith("2021.3.",StringComparison.Ordinal) ? 52 : 60;
        if (!asset.Unity2019)
        {
            SkipArray(t,1);
            Align(t);
        }
        int size=t.ReadInt32();
        long start=entry.Start+t.BaseStream.Position;
        string path=asset.FilePath;
        if (size==0)
        {
            start=asset.Unity2019 ? t.ReadUInt32() : t.ReadInt64();
            size=t.ReadInt32();
            path=Path.Combine(directory,Path.GetFileName(AssetFile.String(t)));
        }
        return new(slot,name,width,height,format,scale,offset,path,start,size);
    }

    internal static bool NeedsBlend(byte minimumAlpha, Surface surface)
    {
        // Compressed opaque atlases can decode a few alpha levels below 255.
        // Custom shaders may still use real transparency even with Standard defaults.
        // Some shaders (including HDRP) omit the Standard shader's _Mode.
        var values=surface.Scalars;
        bool opaque=values.GetValueOrDefault("_ZWrite")==1 &&
            values.GetValueOrDefault("_Mode")==0 &&
            values.GetValueOrDefault("_Surface")==0 &&
            values.GetValueOrDefault("_SurfaceType")==0;
        int threshold=opaque?250:255;
        return minimumAlpha<threshold;
    }

    internal BitmapSource Image(Map map)
    {
        var key=(map.Path,map.Start,map.Size,map.Width,map.Height,map.Format);
        if(!cache.Images.TryGetValue(key,out var image))
            cache.Images[key]=image=map.Decode(true,cache);
        return image;
    }

    internal Map?[] Lightmaps()
    {
        var entry=scene.Entries.Values.FirstOrDefault(e=>e.Type==157);
        if(entry.Size<72) return [];
        using var r=scene.Object(entry);
        r.BaseStream.Position=scene.Unity6?36:32;
        int count=r.ReadInt32();
        if(count<1 || count>4096 || r.BaseStream.Position+36L*count>entry.Size) return [];
        var result=new Map?[count];
        for(int i=0;i<count;i++)
        {
            var ptr=Pointer(r);
            r.BaseStream.Position+=24; // directional map and shadow mask
            if(ptr.Id==0) continue;
            try
            {
                var asset=Owner(scene,ptr);
                var texture=asset.Entries[ptr.Id];
                if(texture.Type!=28) continue;
                using var t=asset.Object(texture);
                result[i]=ReadTexture(asset,texture,t,AssetFile.String(t),"Lightmap",Vector2.One,Vector2.Zero);
            }
            catch(Exception ex) when(ex is IOException or ArgumentException or KeyNotFoundException or InvalidDataException)
            { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }
        return result;
    }

    public Surface Material(Reference reference)
    {
        if (materials.TryGetValue(reference,out var surface)) return surface;
        materials[reference] = surface = new Surface();
        if (reference.Id==0) return surface;
        try
        {
            var owner = Owner(scene,reference);
            var keyId=(owner.FilePath,reference.Id);
            if(cache.Materials.TryGetValue(keyId,out var prior)) return materials[reference]=prior;
            using var r = owner.Object(owner.Entries[reference.Id]);
            surface.Name = AssetFile.String(r);
            Pointer(r);
            void Strings(int n)
            {
                int count = Count(r,4096);
                for (int i=0;i<count*n;i++) AssetFile.String(r);
            }
            if(owner.Unity2019)
                surface.EmissionEnabled=AssetFile.String(r).Split(' ').Any(k=>k is "_EMISSION" or "_EMISSIVE");
            else
            {
                int validKeywords=Count(r,4096);
                for(int i=0;i<validKeywords;i++)
                    surface.EmissionEnabled |= AssetFile.String(r) is "_EMISSION" or "_EMISSIVE";
                Strings(1); // Invalid keywords do not enable shader features.
            }
            r.BaseStream.Position += 12;
            Strings(2);
            Strings(1);
            int maps = Count(r,1024);
            for (int i=0;i<maps;i++)
            {
                string slot = AssetFile.String(r);
                var texture = Pointer(r);
                Vector2 scale = new(r.ReadSingle(),r.ReadSingle());
                Vector2 offset = new(r.ReadSingle(),r.ReadSingle());
                if (texture.Id==0) continue;
                try
                {
                    var asset = Owner(owner,texture);
                    var entry = asset.Entries[texture.Id];
                    using var t = asset.Object(entry);
                    string name = AssetFile.String(t);
                    if (entry.Type!=28) { surface.Settings.Add($"{slot} = {name}"); continue; }
                    surface.Maps.Add(ReadTexture(asset,entry,t,name,slot,scale,offset));
                }
                catch (Exception e) { surface.Settings.Add(slot+" · "+e.Message); }
            }
            for (int group=owner.Unity2019?1:0;group<3;group++)
            {
                int count=Count(r,4096);
                for (int i=0;i<count;i++)
                {
                    string key=AssetFile.String(r);
                    string value;
                    if(group==0) value=r.ReadInt32().ToString();
                    else if(group==1)
                    {
                        surface.Scalars[key]=r.ReadSingle();
                        value=surface.Scalars[key].ToString("G5");
                    }
                    else
                    {
                        var rgb=surface.Colors[key]=AssetFile.Vector(r);
                        value=$"{rgb.X:G4}, {rgb.Y:G4}, {rgb.Z:G4}, {r.ReadSingle():G4}";
                    }
                    surface.Settings.Add($"{key} = {value}");
                }
            }
        }
        catch (Exception e) { surface.Settings.Add(e.Message); }
        if (surface.Base is Map map)
        {
            try
            {
                var image=Image(map);
                surface.Preview=image;
                surface.Transparent=NeedsBlend(cache.Alpha[image],surface);
            }
            catch (Exception e) { surface.Settings.Add(e.Message); }
        }
        foreach(var detail in new[]{surface.Normal,surface.Mask,surface.Occlusion,surface.Rough,surface.Emissive})
        {
            if(detail==null) continue;
            try { surface.Details[detail.Slot]=Image(detail); }
            catch(Exception ex) { surface.Settings.Add(detail.Slot+" · "+ex.Message); }
        }
        if(reference.Id!=0 && surface.Preview!=null)
            cache.Materials[(Owner(scene,reference).FilePath,reference.Id)]=surface;
        return surface;
    }

    public void Dispose()
    {
        foreach (var file in files.Values) file.Dispose();
    }
}
