using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using SkiaSharp;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>Draws a scene with the game's shaders: shadow map, sky, blocks, water, then the final color pass.</summary>
public sealed class SceneRenderer
{
    /// <summary>Drawn this much larger, then shrunk, to smooth the edges.</summary>
    private const int Supersampling = 2;
    private const int ShadowMapSize = 4096;
    private const float ShadowRadius = 48, ViewDistance = 512, Near = 0.1f, Far = 1500;
    private static readonly Vector4 FogColor = new(0.72f, 0.80f, 0.88f, 1);

    private const string SkyVertex = """
        #version 330 core
        uniform mat4 inverseViewProjection;
        out vec3 direction;
        void main() {
            vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2) * 2.0 - 1.0;
            gl_Position = vec4(p, 0.99999, 1);
            vec4 q = inverseViewProjection * vec4(p, 1, 1);
            direction = q.xyz / q.w;
        }
        """;

    /// <summary>The game's sky color for every pixel; its own sky shader needs the client's sky dome mesh.</summary>
    private const string SkyFragment = """
        #version 330 core
        uniform float fogDensityIn;
        uniform float fogMinIn;
        uniform float horizonFog;
        uniform vec3 sunPosition;
        uniform float dayLight;
        uniform vec4 rgbaFogIn;
        in vec3 direction;
        vec4 rgbaFog;
        layout(location = 0) out vec4 outColor;
        #include vertexflagbits.ash
        #include fogandlight.fsh
        #include dither.fsh
        #include skycolor.fsh
        void main() {
            rgbaFog = rgbaFogIn;
            vec4 color, glow;
            getSkyColorAt(normalize(direction) * 250.0, sunPosition, 0.25, clamp(dayLight, 0, 1), horizonFog, color, glow);
            outColor = vec4(color.rgb, 1);
        }
        """;

    private readonly ICoreServerAPI api;
    private readonly Scene scene;
    private readonly int width, height;
    private readonly GameShader blocks, shadows, sky, final;
    private readonly int atlas, atlasLinear, skyColors, sunGlow, white, shadowMap, shadowBuffer, colorBuffer, color, finalBuffer;

    public SceneRenderer(ICoreServerAPI api, Scene scene, int width, int height)
    {
        (this.api, this.scene, this.width, this.height) = (api, scene, width * Supersampling, height * Supersampling);
        GL.LoadBindings(new EglContext());
        api.Logger.Notification("[headlessrender] {0}, OpenGL {1}", GL.GetString(StringName.Renderer), GL.GetString(StringName.Version));

        blocks = new GameShader("chunkopaque");
        shadows = new GameShader("chunkshadowmap");
        final = new GameShader("final");
        sky = new GameShader("sky", SkyVertex, SkyFragment);

        atlas = Texture(scene.Atlas.Bitmap, TextureMinFilter.Nearest);
        atlasLinear = Texture(scene.Atlas.Bitmap, TextureMinFilter.Linear);
        skyColors = Texture(Required("environment/sky"), TextureMinFilter.Linear);
        sunGlow = Texture(Required("environment/sunlight"), TextureMinFilter.Linear);
        using var pixel = new SKBitmap(1, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        pixel.Erase(SKColors.White);
        white = Texture(pixel, TextureMinFilter.Nearest);

        Upload();
        (shadowBuffer, shadowMap) = CreateShadowBuffer();
        (colorBuffer, color) = CreateColorBuffer(depth: true);
        (finalBuffer, _) = CreateColorBuffer(depth: false);
    }

    private SKBitmap Required(string texture) => scene.Atlas.Load(new AssetLocation(texture))
        ?? throw new Exception($"Texture {texture} not found: the game folder has to be a client install, the server download has no textures");

    public void Render(Shot shot, string file)
    {
        var calendar = api.World.Calendar;
        calendar.Add((shot.Hour - calendar.HourOfDay + calendar.HoursPerDay) % calendar.HoursPerDay);
        var towardsSun = calendar.GetSunPosition(scene.Center.ToVec3d(), calendar.TotalDays);
        var sun = new Vector3(towardsSun.X, towardsSun.Y, towardsSun.Z).Normalized();
        var dayLight = Math.Clamp(sun.Y * 2.5f + 0.25f, 0.05f, 1);

        // Everything is relative to the camera, as in the game
        var target = new Vector3(shot.Target[0], shot.Target[1], shot.Target[2]);
        var camera = CameraPosition(shot, target);
        var view = Matrix4.LookAt(Vector3.Zero, target - camera, Vector3.UnitY);
        var projection = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(shot.Fov), (float)width / height, Near, Far);
        var radius = Math.Min(scene.Radius, ShadowRadius);
        var sunView = Matrix4.LookAt(target - camera + sun * 200, target - camera, Vector3.UnitX)
            * Matrix4.CreateOrthographic(radius * 2, radius * 2, 1, 400);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowBuffer);
        GL.Viewport(0, 0, ShadowMapSize, ShadowMapSize);
        GL.Enable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Blend);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.Clear(ClearBufferMask.DepthBufferBit);
        shadows.Use();
        shadows.Set("origin", -camera);
        shadows.Set("mvpMatrix", sunView);
        shadows.Set("perceptionEffectId", 0);
        shadows.SetTexture("tex2d", 0, atlas);
        DrawSolid();

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, colorBuffer);
        GL.Viewport(0, 0, width, height);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.Disable(EnableCap.DepthTest);
        sky.Use();
        SetAtmosphere(sky, sun, dayLight, camera);
        sky.Set("inverseViewProjection", (view * projection).Inverted());
        DrawFullScreen();

        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        blocks.Use();
        SetAtmosphere(blocks, sun, dayLight, camera);
        blocks.Set("origin", -camera);
        blocks.Set("projectionMatrix", projection);
        blocks.Set("modelViewMatrix", view);
        blocks.Set("toShadowMapSpaceMatrixFar", sunView * Matrix4.CreateScale(0.5f) * Matrix4.CreateTranslation(0.5f, 0.5f, 0.5f));
        blocks.Set("shadowRangeFar", 400f);
        blocks.Set("rgbaAmbientIn", dayLight * new Vector3(1, 0.98f, 0.95f));
        blocks.Set("alphaTest", 0.05f);
        blocks.SetTexture("terrainTex", 0, atlas);
        blocks.SetTexture("terrainTexLinear", 1, atlasLinear);
        SetSeason(blocks, camera);
        DrawSolid();
        GL.DrawElements(PrimitiveType.Triangles, scene.Liquid.Count, DrawElementsType.UnsignedInt, scene.Solid.Count * sizeof(uint));

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, finalBuffer);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Blend);
        final.Use();
        final.SetTexture("primaryScene", 0, color);
        final.Set("invFrameSizeIn", new Vector2(1f / width, 1f / height));
        final.Set("gammaLevel", shot.Gamma);
        final.Set("brightnessLevel", 1f);
        final.Set("sepiaLevel", 0.2f);
        final.Set("sunPos3dIn", sun);
        final.Set("playerViewVector", (target - camera).Normalized());
        DrawFullScreen();

        if (GL.GetError() is var error and not ErrorCode.NoError) throw new Exception("OpenGL error " + error);
        Save(file);
    }

    /// <summary>On a circle around the target, but never in the ground.</summary>
    private Vector3 CameraPosition(Shot shot, Vector3 target)
    {
        float yaw = MathHelper.DegreesToRadians(shot.Yaw), pitch = MathHelper.DegreesToRadians(shot.Pitch);
        var camera = target + shot.Distance * new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        int x = (int)MathF.Floor(camera.X), z = (int)MathF.Floor(camera.Z);
        if (Math.Abs(x) <= scene.Radius && Math.Abs(z) <= scene.Radius)
        {
            var ground = api.World.BlockAccessor.GetTerrainMapheightAt(new BlockPos(scene.Center.X + x, 0, scene.Center.Z + z)) + 1 - scene.Center.Y;
            camera.Y = Math.Max(camera.Y, ground + 1);
        }

        return camera;
    }

    private void SetAtmosphere(GameShader shader, Vector3 sun, float dayLight, Vector3 camera)
    {
        shader.Set("rgbaFogIn", FogColor);
        shader.Set("fogDensityIn", 0.0011f);
        shader.Set("horizonFog", 0.2f);
        shader.Set("sunPosition", sun);
        shader.Set("lightPosition", sun);
        shader.Set("dayLight", dayLight);
        shader.Set("shadowIntensity", 0.9f);
        shader.Set("viewDistance", ViewDistance);
        shader.Set("viewDistanceLod0", ViewDistance / 2);
        shader.Set("zNear", Near);
        shader.Set("zFar", Far);
        shader.Set("horizontalResolution", width);
        shader.Set("frameSize", new Vector2(width, height));
        shader.Set("playerToSealevelOffset", scene.Center.Y + camera.Y - api.World.SeaLevel);
        shader.Set("perceptionEffectId", 0); // defaults to a drunken sway
        shader.SetTexture("shadowMapFar", 2, shadowMap);
        shader.Set("shadowMapWidthInv", 1f / ShadowMapSize);
        shader.Set("shadowMapHeightInv", 1f / ShadowMapSize);
        shader.SetTexture("sky", 3, skyColors);
        shader.SetTexture("glow", 4, sunGlow);
        shader.SetTexture("liquidDepth", 5, white); // no water in front of anything
    }

    private void SetSeason(GameShader shader, Vector3 camera)
    {
        var accessor = api.World.BlockAccessor;
        var warmer = accessor.GetClimateAt(scene.Center, EnumGetClimateMode.NowValues).Temperature
            - accessor.GetClimateAt(scene.Center, EnumGetClimateMode.WorldGenValues).Temperature;
        shader.Set("colorMapRects", scene.ColorMaps.Rects);
        shader.Set("atlasHeight", (float)BlockAtlas.Size);
        shader.Set("seasonRel", api.World.Calendar.GetSeasonRel(scene.Center));
        shader.Set("seasonTemperature", warmer * Climate.TemperatureScaleConversion / 255);
        shader.Set("seaLevel", (float)api.World.SeaLevel);
        // Only used for noise patterns, which lose precision far from zero
        shader.Set("playerpos", new Vector3(scene.Center.X % 4096 + camera.X, scene.Center.Y + camera.Y, scene.Center.Z % 4096 + camera.Z));
        shader.Set("windWaveIntensity", 0.3f);
        shader.Set("windSpeed", 0.2f);
        shader.Set("timeCounter", 5f);
        shader.Set("windWaveCounter", 5f);
    }

    private void DrawSolid() => GL.DrawElements(PrimitiveType.Triangles, scene.Solid.Count, DrawElementsType.UnsignedInt, 0);

    private static void DrawFullScreen() => GL.DrawArrays(PrimitiveType.Triangles, 0, 3);

    private void Save(string file)
    {
        using var large = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        GL.ReadPixels(0, 0, width, height, PixelFormat.Rgba, PixelType.UnsignedByte, large.GetPixels());
        int w = width / Supersampling, h = height / Supersampling;
        using var small = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(small))
        using (var image = SKImage.FromBitmap(large))
        {
            canvas.Scale(1, -1, 0, h / 2f); // OpenGL's rows start at the bottom
            canvas.DrawImage(image, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        using var stream = File.Create(file);
        if (!small.Encode(stream, SKEncodedImageFormat.Png, 100)) throw new Exception("Could not write " + file);
    }

    private void Upload()
    {
        const int stride = Scene.FloatsPerVertex * sizeof(float);
        GL.BindVertexArray(GL.GenVertexArray());
        Buffer(BufferTarget.ArrayBuffer, CollectionsMarshal.AsSpan(scene.Floats));
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, 5 * sizeof(float));
        Buffer(BufferTarget.ArrayBuffer, CollectionsMarshal.AsSpan(scene.Ints));
        GL.VertexAttribIPointer(3, 1, VertexAttribIntegerType.Int, Scene.IntsPerVertex * sizeof(int), 0);
        GL.VertexAttribIPointer(4, 1, VertexAttribIntegerType.Int, Scene.IntsPerVertex * sizeof(int), sizeof(int));
        for (var i = 0; i < 5; i++) GL.EnableVertexAttribArray(i);
        Buffer(BufferTarget.ElementArrayBuffer, [.. scene.Solid, .. scene.Liquid]);
    }

    private static void Buffer<T>(BufferTarget target, Span<T> data) where T : unmanaged
    {
        GL.BindBuffer(target, GL.GenBuffer());
        GL.BufferData(target, data.Length * Marshal.SizeOf<T>(), ref MemoryMarshal.GetReference(data), BufferUsageHint.StaticDraw);
    }

    private static int Texture(SKBitmap bitmap, TextureMinFilter filter)
    {
        var texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, bitmap.Width, bitmap.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, bitmap.GetPixels());
        SetSampling((int)filter);
        return texture;
    }

    private static void SetSampling(int filter)
    {
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, filter);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, filter);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
    }

    private static (int Buffer, int Texture) CreateShadowBuffer()
    {
        var texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.DepthComponent32, ShadowMapSize, ShadowMapSize, 0, PixelFormat.DepthComponent, PixelType.Float, 0);
        SetSampling((int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareFunc, (int)All.Lequal);
        var buffer = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, buffer);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, texture, 0);
        GL.DrawBuffer(DrawBufferMode.None);
        return (buffer, texture);
    }

    private (int Buffer, int Texture) CreateColorBuffer(bool depth)
    {
        var buffer = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, buffer);
        var texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, 0);
        SetSampling((int)TextureMinFilter.Linear);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, 0);
        if (depth)
        {
            var renderbuffer = GL.GenRenderbuffer();
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, renderbuffer);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, width, height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, renderbuffer);
        }

        if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete) throw new Exception("Framebuffer incomplete");
        return (buffer, texture);
    }
}
