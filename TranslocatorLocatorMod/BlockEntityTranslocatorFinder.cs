using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>A placed lantern: keeps the charge of the lantern that was placed, so picking it up gives it back.</summary>
public class BlockEntityTranslocatorFinder : BlockEntity
{
    public float Charge { get; private set; }

    public override void OnBlockPlaced(ItemStack? byItemStack = null)
    {
        base.OnBlockPlaced(byItemStack);
        Charge = FinderRules.GetCharge(byItemStack);
        MarkDirty();
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetFloat(FinderRules.ChargeAttribute, Charge);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
    {
        base.FromTreeAttributes(tree, worldAccessForResolve);
        Charge = tree.GetFloat(FinderRules.ChargeAttribute);
    }
}
