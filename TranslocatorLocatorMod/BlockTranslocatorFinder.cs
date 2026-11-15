using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>
/// The Resonance Lantern. Placed (on the ground, a wall or hanging, like a vanilla lantern) it is a lamp. Held in either hand with
/// charge left, it senses the nearest broken translocator (see <see cref="FinderServer"/>), and its light pulses and brightens when
/// the player faces it (see <see cref="FinderClient"/>). Right-clicking the air moves on to the next one. One temporal gear in the
/// crafting grid charges it fully; the charge stays with the lantern when it is placed and picked up again.
/// </summary>
public class BlockTranslocatorFinder : Block
{
    /// <summary>Light value when held without charge: a dim lamp.</summary>
    private const byte EmptyLight = 7;

    /// <summary>Light values while searching: steady when there is nothing to sense, and the range the pulse moves in.</summary>
    private const byte SearchLight = 12, PulseLow = 9, PulseHigh = 22;

    private readonly byte[][] lightByValue = new byte[32][];

    /// <summary>The held lantern that searches: a charged one in the right hand, else the left; failing that an empty one in
    /// either; else null.</summary>
    public static ItemSlot? HeldFinderSlot(EntityAgent? entity)
    {
        if (entity == null) return null;
        ItemSlot?[] hands = [entity.RightHandItemSlot, entity.LeftHandItemSlot];
        return hands.FirstOrDefault(s => s?.Itemstack?.Block is BlockTranslocatorFinder && FinderRules.GetCharge(s.Itemstack) > 0)
               ?? hands.FirstOrDefault(s => s?.Itemstack?.Block is BlockTranslocatorFinder);
    }

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        byte[]? hsv = LightHsv;
        if (hsv == null || hsv.Length < 3) hsv = [33, 5, 16];
        for (var v = 0; v < lightByValue.Length; v++) lightByValue[v] = [hsv[0], hsv[1], (byte)v];
    }

    // ------------------------------------------------------------------ light

    public override byte[] GetLightHsv(IBlockAccessor blockAccessor, BlockPos pos, ItemStack? stack = null)
    {
        var placed = base.GetLightHsv(blockAccessor, pos, stack);
        if (pos != null || stack == null) return placed;

        if (FinderRules.GetCharge(stack) <= 0) return lightByValue[EmptyLight];
        if (api is ICoreClientAPI && FinderClient.Instance is { } client && client.IsOwnHeldStack(stack))
        {
            if (!client.Searching) return placed;
            if (!client.HasTarget) return lightByValue[SearchLight];
            return lightByValue[(int)Math.Round(PulseLow + (PulseHigh - PulseLow) * client.LightLevel)];
        }
        return placed;
    }

    // ------------------------------------------------------------------ held: next target

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel,
        bool firstEvent, ref EnumHandHandling handling)
    {
        // Aimed at a block: place the lantern as usual. Into the air: move on to the next broken translocator.
        if (blockSel != null || entitySel != null || !firstEvent || FinderRules.GetCharge(slot.Itemstack) <= 0)
        {
            base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
            return;
        }

        handling = EnumHandHandling.PreventDefault;
        if (api is ICoreServerAPI && byEntity is EntityPlayer { Player: IServerPlayer player })
            api.ModLoader.GetModSystem<TranslocatorLocatorModSystem>().Server?.Skip(player);
        else if (api is ICoreClientAPI capi)
            capi.World.PlaySoundAt(new AssetLocation("game:sounds/tick"), byEntity, null, false, 8, 0.6f);
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
    {
        var help = new List<WorldInteraction>(base.GetHeldInteractionHelp(inSlot) ?? []);
        if (FinderRules.GetCharge(inSlot.Itemstack) > 0)
            help.Add(new WorldInteraction { ActionLangCode = "nf3ttranslocatorlocator:heldhelp-next", MouseButton = EnumMouseButton.Right });
        return help.ToArray();
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
        AppendCharge(dsc, FinderRules.GetCharge(inSlot.Itemstack));
    }

    public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
    {
        var dsc = new StringBuilder(base.GetPlacedBlockInfo(world, pos, forPlayer));
        if (world.BlockAccessor.GetBlockEntity(pos) is BlockEntityTranslocatorFinder be) AppendCharge(dsc, be.Charge);
        return dsc.ToString();
    }

    private static void AppendCharge(StringBuilder dsc, float charge)
    {
        dsc.AppendLine(charge > 0
            ? Lang.Get("nf3ttranslocatorlocator:info-charge", FinderRules.Percent(charge))
            : Lang.Get("nf3ttranslocatorlocator:info-empty"));
    }

    // ------------------------------------------------------------------ the charge travels with the lantern

    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
    {
        var stack = base.OnPickBlock(world, pos);
        if (stack != null && world.BlockAccessor.GetBlockEntity(pos) is BlockEntityTranslocatorFinder be)
            FinderRules.SetCharge(stack, be.Charge);
        return stack!;
    }

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
    {
        var drops = base.GetDrops(world, pos, byPlayer, dropQuantityMultiplier) ?? [];
        if (world.BlockAccessor.GetBlockEntity(pos) is BlockEntityTranslocatorFinder be)
            foreach (var drop in drops)
                if (drop?.Block is BlockTranslocatorFinder)
                    FinderRules.SetCharge(drop, be.Charge);
        return drops;
    }

    // ------------------------------------------------------------------ charging with a temporal gear

    /// <summary>A full lantern does not take another gear.</summary>
    public override bool MatchesForCrafting(ItemStack inputStack, IRecipeBase recipe, IRecipeIngredient ingredient)
    {
        if (inputStack.Block is BlockTranslocatorFinder && FinderRules.IsFull(FinderRules.GetCharge(inputStack))) return false;
        return base.MatchesForCrafting(inputStack, recipe, ingredient);
    }

    /// <summary>Lantern + temporal gear: a full lantern. A newly built lantern starts empty.</summary>
    public override void OnCreatedByCrafting(ItemSlot[] allInputslots, ItemSlot outputSlot, IRecipeBase byRecipe)
    {
        base.OnCreatedByCrafting(allInputslots, outputSlot, byRecipe);
        if (outputSlot.Itemstack == null) return;
        var recharging = allInputslots.Any(s => s.Itemstack?.Block is BlockTranslocatorFinder);
        FinderRules.SetCharge(outputSlot.Itemstack, recharging ? FinderRules.FullCharge : 0);
    }
}
