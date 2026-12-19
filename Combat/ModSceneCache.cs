using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Modding;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// Keeps mod-owned scenes alive across scene changes.
/// The game's <c>PreloadManager</c> drops scenes that are not part of the base game.
/// </summary>
internal static class ModSceneCache
{
	private static readonly Dictionary<string, PackedScene> Scenes = new();
	private static readonly HashSet<string> Loading = new();

	// Request on the game thread and let Godot load the packed scene and its dependencies.
	// The first actual use and the warmup share one request, including when a save opens in combat.
	internal static async Task Prepare(string path, SceneTree tree)
	{
		if (Scenes.ContainsKey(path) || Loading.Contains(path)) return;
		string resource = $"res://{SquMod.ModId}/{path}";
		if (ResourceLoader.LoadThreadedRequest(resource, "PackedScene") != Error.Ok) return;
		Loading.Add(path);
		while (Loading.Contains(path) &&
			ResourceLoader.LoadThreadedGetStatus(resource) == ResourceLoader.ThreadLoadStatus.InProgress)
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		if (Loading.Contains(path)) Finish(path);
	}

	private static void Finish(string path)
	{
		if (!Loading.Remove(path)) return;
		if (ResourceLoader.LoadThreadedGet($"res://{SquMod.ModId}/{path}") is PackedScene scene)
			Scenes[path] = scene;
	}

	public static PackedScene? Get(string path)
	{
		Finish(path);
		if (Scenes.TryGetValue(path, out PackedScene? cached)
			&& GodotObject.IsInstanceValid(cached))
		{
			return cached;
		}

		PackedScene? scene = ModStorage.For(SquMod.ModId).Load<PackedScene>(path);
		if (scene == null)
		{
			Scenes.Remove(path);
			return null;
		}

		Scenes[path] = scene;
		return scene;
	}
}
