using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Modding;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// Keeps mod-owned scenes alive across scene changes within one run.
/// The game's <c>PreloadManager</c> drops scenes that are not part of the base game.
/// </summary>
internal static class ModSceneCache
{
	private static readonly Dictionary<string, PackedScene> Scenes = new();
	private static readonly Dictionary<string, CancellationToken> Loading = new();

	// Request on the game thread and let Godot load the packed scene and its dependencies.
	// The first actual use and the warmup share one request, including when a save opens in combat.
	internal static async Task Prepare(string path, SceneTree tree, CancellationToken token)
	{
		if (token.IsCancellationRequested || Scenes.ContainsKey(path)) return;
		string resource = $"res://{SquMod.ModId}/{path}";
		if (!Loading.ContainsKey(path) && ResourceLoader.LoadThreadedRequest(resource, "PackedScene") != Error.Ok)
			return;
		// A quick restart may adopt an unfinished request. Only its current owner
		// may publish or discard the result. A foreground Get can consume it first.
		Loading[path] = token;
		while (Loading.TryGetValue(path, out var owner) && owner == token)
		{
			if (ResourceLoader.LoadThreadedGetStatus(resource) != ResourceLoader.ThreadLoadStatus.InProgress)
			{
				Finish(path, token.IsCancellationRequested);
				return;
			}
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		}
	}

	internal static void Release()
	{
		foreach (var scene in Scenes.Values) scene.Dispose();
		Scenes.Clear();
		// Godot still requires a Get for each outstanding threaded request. Its owner
		// drains it asynchronously and discards the result after cancellation.
	}

	private static void Finish(string path, bool discard = false)
	{
		if (!Loading.Remove(path)) return;
		if (ResourceLoader.LoadThreadedGet($"res://{SquMod.ModId}/{path}") is not PackedScene scene) return;
		if (discard) scene.Dispose();
		else Scenes[path] = scene;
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
