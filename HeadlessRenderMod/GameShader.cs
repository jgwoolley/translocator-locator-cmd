using System.Text.RegularExpressions;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using Vintagestory.API.Config;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>A shader program made from the game's shader sources, with its settings and includes filled in as the client does.</summary>
public sealed partial class GameShader
{
    /// <summary>The graphics settings. Every other setting the sources test is off.</summary>
    private static readonly Dictionary<string, int> Settings = new()
    {
        ["SHADOWQUALITY"] = 1,
        ["SHINYEFFECT"] = 1,
        ["WAVINGSTUFF"] = 1,
        ["DYNLIGHTS"] = 0,
        ["MINBRIGHT"] = 0,
    };

    private readonly int program = GL.CreateProgram();
    private readonly string name;

    /// <summary>A shader of the game, by file name.</summary>
    public GameShader(string name) : this(name, ReadShader(name + ".vsh"), ReadShader(name + ".fsh"))
    {
    }

    /// <summary>Own source, which can <c>#include</c> the game's.</summary>
    public GameShader(string name, string vertex, string fragment)
    {
        this.name = name;
        foreach (var (type, source) in new[] { (ShaderType.VertexShader, vertex), (ShaderType.FragmentShader, fragment) })
        {
            var shader = GL.CreateShader(type);
            GL.ShaderSource(shader, Preprocess(source));
            GL.CompileShader(shader);
            GL.GetShader(shader, ShaderParameter.CompileStatus, out var compiled);
            if (compiled == 0) throw new Exception($"{name} {type}: {GL.GetShaderInfoLog(shader)}");
            GL.AttachShader(program, shader);
        }

        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out var linked);
        if (linked == 0) throw new Exception($"{name}: {GL.GetProgramInfoLog(program)}");
    }

    private static string ReadShader(string file) => File.ReadAllText(Path.Combine(GamePaths.AssetsPath, "game", "shaders", file));

    private static string Preprocess(string source)
    {
        var included = new HashSet<string>();
        string Include(string text) => IncludeLine().Replace(text, match => included.Add(match.Groups[1].Value)
            ? Include(File.ReadAllText(Path.Combine(GamePaths.AssetsPath, "game", "shaderincludes", match.Groups[1].Value)))
            : "");
        source = Include(source);

        var tested = ConditionLine().Matches(source).SelectMany(m => SettingName().Matches(m.Groups[1].Value.Split("//")[0])).Select(m => m.Value)
            .Where(s => !Regex.IsMatch(source, $@"#define\s+{s}\b"));
        var defines = string.Concat(tested.Union(Settings.Keys).Select(s => $"#define {s} {Settings.GetValueOrDefault(s)}\n"));
        return VersionLine().Replace(source, "#version 330 core\n#extension GL_ARB_explicit_attrib_location: enable\n" + defines, 1);
    }

    [GeneratedRegex(@"^\s*#include\s+(\S+)", RegexOptions.Multiline)] private static partial Regex IncludeLine();
    [GeneratedRegex(@"^\s*#(?:el)?if\s+(.*)$", RegexOptions.Multiline)] private static partial Regex ConditionLine();
    [GeneratedRegex("[A-Z_][A-Z0-9_]+")] private static partial Regex SettingName();
    [GeneratedRegex("^\\s*#version.*$", RegexOptions.Multiline)] private static partial Regex VersionLine();

    public GameShader Use()
    {
        GL.UseProgram(program);
        return this;
    }

    // Uniforms the compiler removed have no location (-1), which OpenGL ignores.
    private int At(string uniform) => GL.GetUniformLocation(program, uniform);
    public void Set(string uniform, float value) => GL.Uniform1(At(uniform), value);
    public void Set(string uniform, int value) => GL.Uniform1(At(uniform), value);
    public void Set(string uniform, Vector2 value) => GL.Uniform2(At(uniform), value);
    public void Set(string uniform, Vector3 value) => GL.Uniform3(At(uniform), value);
    public void Set(string uniform, Vector4 value) => GL.Uniform4(At(uniform), value);
    public void Set(string uniform, Vector4[] values) => GL.Uniform4(At(uniform), values.Length, ref values[0].X);
    public void Set(string uniform, Matrix4 value) => GL.UniformMatrix4(At(uniform), false, ref value);

    public void SetTexture(string uniform, int unit, int texture)
    {
        GL.ActiveTexture(TextureUnit.Texture0 + unit);
        GL.BindTexture(TextureTarget.Texture2D, texture);
        Set(uniform, unit);
    }

    public override string ToString() => name;
}
