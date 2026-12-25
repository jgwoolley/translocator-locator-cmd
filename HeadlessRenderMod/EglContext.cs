using System.Runtime.InteropServices;
using OpenTK;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>An OpenGL context without a window, a display server or a GPU (Mesa's surfaceless EGL platform). Linux only.</summary>
public sealed unsafe class EglContext : IBindingsContext
{
    private const string Lib = "libEGL.so.1";
    private const int PlatformSurfacelessMesa = 0x31DD, OpenGlApi = 0x30A2, None = 0x3038;
    private const int RenderableType = 0x3040, OpenGlBit = 8, SurfaceType = 0x3033, PbufferBit = 1;
    private const int MajorVersion = 0x3098, MinorVersion = 0x30FB, ProfileMask = 0x30FD, CoreProfile = 1;

    [DllImport(Lib)] private static extern IntPtr eglGetProcAddress(string name);
    [DllImport(Lib)] private static extern int eglInitialize(IntPtr display, out int major, out int minor);
    [DllImport(Lib)] private static extern int eglBindAPI(int api);
    [DllImport(Lib)] private static extern int eglChooseConfig(IntPtr display, int[] attributes, IntPtr[] configs, int size, out int count);
    [DllImport(Lib)] private static extern IntPtr eglCreateContext(IntPtr display, IntPtr config, IntPtr share, int[] attributes);
    [DllImport(Lib)] private static extern int eglMakeCurrent(IntPtr display, IntPtr draw, IntPtr read, IntPtr context);
    [DllImport(Lib)] private static extern int eglGetError();

    public EglContext()
    {
        var getDisplay = (delegate* unmanaged<int, IntPtr, IntPtr, IntPtr>)eglGetProcAddress("eglGetPlatformDisplayEXT");
        var display = getDisplay == null ? 0 : getDisplay(PlatformSurfacelessMesa, 0, 0);
        if (display == 0 || eglInitialize(display, out _, out _) == 0) throw Failed("no surfaceless EGL display (is Mesa installed?)");

        eglBindAPI(OpenGlApi);
        var configs = new IntPtr[1];
        eglChooseConfig(display, [RenderableType, OpenGlBit, SurfaceType, PbufferBit, None], configs, 1, out _);
        var context = eglCreateContext(display, configs[0], 0, [MajorVersion, 4, MinorVersion, 3, ProfileMask, CoreProfile, None]);
        if (context == 0 || eglMakeCurrent(display, 0, 0, context) == 0) throw Failed("could not create an OpenGL 4.3 context");
    }

    public IntPtr GetProcAddress(string name) => eglGetProcAddress(name);

    private static Exception Failed(string what) => new($"EGL: {what}, error 0x{eglGetError():x}");
}
