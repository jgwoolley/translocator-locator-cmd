#nullable enable

using System.Linq;
using Vintagestory.API.Common;

namespace Nf3t.VintageStory.TranslocatorRepair;

public class TranslocatorRepairModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        api.RegisterBlockBehaviorClass("TranslocatorRepair", typeof(BlockBehaviorTranslocatorRepair));
    }

    // TEMPORARY repair logging (remove before release): does the ruined translocator have the behaviour on this side?
    public override void AssetsFinalize(ICoreAPI api)
    {
        base.AssetsFinalize(api);
        foreach (var code in new[] { "statictranslocator-unrepairable-north", "statictranslocator-broken-north" })
        {
            var block = api.World.GetBlock(new AssetLocation(code));
            api.Logger.Notification($"[nf3ttranslocatorrepair {api.Side}] {code}: " +
                                    (block == null ? "NOT FOUND" :
                                        $"class {block.GetType().Name}, behaviors [{string.Join(", ", block.BlockBehaviors.Select(b => b.GetType().Name))}], " +
                                        $"collectible behaviors [{string.Join(", ", block.CollectibleBehaviors.Select(b => b.GetType().Name))}]"));
        }
    }
}
