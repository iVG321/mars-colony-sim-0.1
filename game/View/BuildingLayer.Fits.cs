using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;
using Model = MarsColony.View.Models.Model;

namespace MarsColony.View;

/// <summary>What the building layer lends the upgrades on its buildings (UpgradeLayer): the same paint and the same state.</summary>
public sealed partial class BuildingLayer
{
    /// <summary>The material of an upgrade's part; site: while the crew fit it, it goes up like a building does (frame, panels, lamps).</summary>
    internal static ShaderMaterial FitMaterial(ModelPart part, Model model, bool site, bool litRoom)
    {
        if (part.Bags) return BagsMaterial(site);
        var m = Material(part, site: site ? SiteOf.Of(model, Vector3.Zero) : null);
        return litRoom && part.Layer == PartLayer.Floor ? InLitRoom(m) : m;
    }

    /// <summary>The same for what stands in a room with lamps of its own, where no light falls from outside (Models.Room.cs).</summary>
    static ShaderMaterial InLitRoom(ShaderMaterial m)
    {
        if (InLitRooms.TryGetValue(m, out var lit)) return lit;
        lit = (ShaderMaterial)m.Duplicate();
        lit.SetShaderParameter("roomlit", 1f);
        return InLitRooms[m] = lit;
    }
    static readonly Dictionary<ShaderMaterial, ShaderMaterial> InLitRooms = new();

    static readonly ShaderMaterial?[] s_bags = new ShaderMaterial?[2];
    static ShaderMaterial BagsMaterial(bool site)
    {
        if (s_bags[site ? 1 : 0] is { } made) return made;
        var m = s_bags[site ? 1 : 0] = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/bags.gdshader") };
        var look = Inside.Book;
        m.SetShaderParameter("site", site ? 1f : 0f); m.SetShaderParameter("sill", look.SillM); m.SetShaderParameter("turns", new Vector2(look.TurnsFrom, look.TurnsTo));
        return m;
    }

    /// <summary>The bags on the walls stand with the walls: roofs on, or off.</summary>
    internal static void CutBags(bool cut) { foreach (bool site in new[] { false, true }) BagsMaterial(site).SetShaderParameter("cut", cut ? 1f : 0f); }

    /// <summary>Three numbers a building of the snapshot: its lights, its brightness and how short it is of what it asked (as Apply left them).</summary>
    internal void CopyState(ref float[] into, ColonySnapshot s)
    {
        if (into.Length < s.Buildings.Count * 3) into = new float[s.Buildings.Count * 3];
        foreach (var set in _kinds.Values)
            for (int k = 0; k < set.Buildings.Count; k++)
                if (set.Buildings[k] < s.Buildings.Count) Array.Copy(set.State, k * 4, into, set.Buildings[k] * 3, 3);
    }

    /// <summary>One building alone with its roof off, for a picture.</summary>
    public static Node3D Open(BuildingDef def, GameData data, Vector3 at)
    {
        var model = ModelOf(def, data);
        var root = Lone(model, at, open: true);   // with its floor: one child a part
        for (int i = 0; i < model.Parts.Count; i++) if (!UpgradeLayer.Shows(model.Parts[i], true)) root.GetChild<Node3D>(i).Visible = false;
        return root;
    }
}
