using System;
using OpenTK.Graphics.OpenGL4;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

internal sealed partial class SceneView
{
    int axesLocation,samples,filter=4,limit=1,maxSamples;
    bool anisotropic;
    Target? msTarget;

    internal void ConfigureGraphics(int aa,int af)
    {
        samples=aa is 2 or 4 or 8?aa:0;
        filter=Math.Clamp(af,1,16);
        if(program==0) return;
        MakeCurrent();
        msTarget?.Dispose();
        msTarget=null;
        foreach(int tex in textures.Values)
        {
            GL.BindTexture(TextureTarget.Texture2D,tex);
            ApplyFilter();
        }
        Invalidate();
    }

    void InitFiltering()
    {
        GL.GetInteger(GetPName.MaxSamples,out maxSamples);
        GL.GetInteger(GetPName.NumExtensions,out int count);
        for(int i=0;i<count;i++)
            if(GL.GetString(StringNameIndexed.Extensions,i) is "GL_EXT_texture_filter_anisotropic" or "GL_ARB_texture_filter_anisotropic")
            {
                anisotropic=true;
                GL.GetInteger((GetPName)0x84FF,out limit);
                break;
            }
    }
    void ApplyFilter()
    {
        if(anisotropic) GL.TexParameter(TextureTarget.Texture2D,(TextureParameterName)0x84FE,(float)Math.Min(filter,limit));
    }

    sealed class Target : IDisposable
    {
        internal readonly int Width,Height,Id=GL.GenFramebuffer();
        readonly int color=GL.GenRenderbuffer(),depth=GL.GenRenderbuffer();
        internal Target(int w,int h,int aa)
        {
            Width=w; Height=h;
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,Id);
            void Attach(int id,RenderbufferStorage format,FramebufferAttachment slot)
            {
                GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,id);
                if(aa>1) GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer,aa,format,w,h);
                else GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,format,w,h);
                GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,slot,RenderbufferTarget.Renderbuffer,id);
            }
            Attach(color,RenderbufferStorage.Rgba8,FramebufferAttachment.ColorAttachment0);
            Attach(depth,RenderbufferStorage.DepthComponent24,FramebufferAttachment.DepthAttachment);
            if(GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer)!=FramebufferErrorCode.FramebufferComplete)
            {
                Dispose();
                throw new InvalidOperationException("OpenGL framebuffer unavailable");
            }
        }
        public void Dispose()
        {
            GL.DeleteFramebuffer(Id);
            GL.DeleteRenderbuffer(color);
            GL.DeleteRenderbuffer(depth);
        }
    }

    public void Draw(bool picking)
    {
        if(program==0 || Width<1 || Height<1) return;
        MakeCurrent();
        int aa=Math.Min(samples,maxSamples);
        if(!picking && aa>1)
        {
            if(msTarget==null || msTarget.Width!=Width || msTarget.Height!=Height)
            {
                msTarget?.Dispose();
                msTarget=null;
                try { msTarget=new Target(Width,Height,aa); }
                catch(InvalidOperationException) { samples=0; }
            }
            if(msTarget!=null)
            {
                Resolve(msTarget,0);
                return;
            }
        }
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);
        Render(picking,Width,Height);
    }

    void Resolve(Target src,int dest)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,src.Id);
        Render(false,src.Width,src.Height);
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer,dest);
        GL.BlitFramebuffer(0,0,src.Width,src.Height,0,0,src.Width,src.Height,
            ClearBufferMask.ColorBufferBit,BlitFramebufferFilter.Nearest);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,dest);
    }

    internal BitmapSource Snapshot(int width)
    {
        if(program==0 || Width<1 || Height<1) throw new InvalidOperationException("No viewport");
        MakeCurrent();
        int height=Math.Max(1,(int)Math.Round((double)width*Height/Width));
        if(height>4320) { width=(int)((long)width*4320/height); height=4320; }
        var previous=Selection;
        try
        {
            Selection=null;
            using var output=new Target(width,height,0);
            var aa=Math.Min(samples,maxSamples);
            if(aa>1)
            {
                using var ms=new Target(width,height,aa);
                Resolve(ms,output.Id);
            }
            else Render(false,width,height);
            var bytes=new byte[width*height*4];
            GL.ReadPixels(0,0,width,height,PixelFormat.Bgra,PixelType.UnsignedByte,bytes);
            int stride=width*4;
            var temp=new byte[stride];
            for(int y=0;y<height/2;y++)
            {
                int top=y*stride,bottom=(height-y-1)*stride;
                System.Buffer.BlockCopy(bytes,top,temp,0,stride);
                System.Buffer.BlockCopy(bytes,bottom,bytes,top,stride);
                System.Buffer.BlockCopy(temp,0,bytes,bottom,stride);
            }
            var image=BitmapSource.Create(width,height,96,96,System.Windows.Media.PixelFormats.Bgr32,null,bytes,stride);
            image.Freeze();
            return image;
        }
        finally
        {
            Selection=previous;
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);
            GL.Viewport(0,0,Width,Height);
            Invalidate();
        }
    }
}
