using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>The job file: one world, the blocks to put in it, and the pictures to take. See README.md for the fields.</summary>
public class RenderJob
{
    /// <summary>The world's seed. render.sh passes it to the server; it is only here so that the field is known.</summary>
    public string Seed = "1";
    public int Width = 1600;
    public int Height = 900;
    /// <summary>The scene's centre, in blocks east and south of the world's spawn.</summary>
    public int[] Center = [0, 0];
    /// <summary>How far from the centre the world is drawn, in blocks.</summary>
    public int Radius = 72;
    /// <summary>Removes plants and trees this far around the centre.</summary>
    public int ClearRadius;
    /// <summary>Days added to the calendar (a new world starts on 1 May).</summary>
    public float Days;
    public Placement[] Place = [];
    public Shot[] Shots = [];

    public static RenderJob Load(string path) =>
        JsonConvert.DeserializeObject<RenderJob>(File.ReadAllText(path), new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        }) ?? throw new Exception("Empty job file " + path);
}

public class Placement
{
    public string Block = "";
    /// <summary>[east, south] of the centre, on the ground, or [east, up, south] with "up" counted from the ground.</summary>
    public int[] At = [0, 0];
    /// <summary>Merged into the block entity's saved attributes.</summary>
    public JObject? BlockEntity;
}

public class Shot
{
    public string Output = "";
    /// <summary>The point looked at: [east, up, south] of the centre block's lower north-west corner.</summary>
    public float[] Target = [0.5f, 1f, 0.5f];
    /// <summary>Where the camera stands around the target, in degrees: 0 is south of it, 90 is east.</summary>
    public float Yaw;
    /// <summary>How far the camera looks down, in degrees.</summary>
    public float Pitch = 14;
    public float Distance = 10;
    public float Fov = 60;
    public float Hour = 10;
    /// <summary>Only makes the picture brighter or darker. The value that matches the game isn't known yet.</summary>
    public float Gamma = 1.4f;
}

public static class JsonAttributes
{
    /// <summary>
    /// Like the game's own JSON conversion, but whole numbers become ints and fractions floats, which is how block
    /// entities store them. <c>{ "$stack": "game:stick" }</c> becomes an item stack.
    /// </summary>
    public static IAttribute From(JToken token, IWorldAccessor world)
    {
        switch (token.Type)
        {
            case JTokenType.Integer: return new IntAttribute((int)token);
            case JTokenType.Float: return new FloatAttribute((float)token);
            case JTokenType.Boolean: return new BoolAttribute((bool)token);
            case JTokenType.String: return new StringAttribute((string)token!);
            case JTokenType.Object when token["$stack"] is { } code:
                var location = new AssetLocation((string)code!);
                CollectibleObject? collectible = world.GetItem(location);
                collectible ??= world.GetBlock(location);
                return new ItemstackAttribute(new ItemStack(collectible ?? throw new Exception("No item or block " + location)));
            case JTokenType.Object:
                var tree = new TreeAttribute();
                foreach (var property in ((JObject)token).Properties()) tree[property.Name] = From(property.Value, world);
                return tree;
            default: throw new Exception($"Unsupported value in blockEntity: {token}");
        }
    }
}
