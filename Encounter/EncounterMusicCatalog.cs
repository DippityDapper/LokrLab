using System;
using System.Collections.Generic;
using DarkTonic.MasterAudio;
using Ironhide.AssetBundles;
using Ironhide.Legends;
using Ironhide.Legends.Utils;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Lists vanilla MasterAudio fight-music tracks for the Encounter music picker.</summary>
	/// <remarks>
	/// Two sources: songs already on the live "Music" playlist (needs a MasterAudio instance,
	/// which Setup/Sandbox embeds have), and <c>DynamicSoundGroupHUDMusic*</c> prefabs in the
	/// sounds bundle (the banks room Lua preloads). Cached after the first successful scan.
	/// </remarks>
	internal static class EncounterMusicCatalog
	{
		private const string FightPlaylist = "Music";
		private const string HudMusicToken = "HUDMusic";
		private static List<string> cached;

		/// <summary>Sorted vanilla track ids. Cached after the first non-empty scan.</summary>
		internal static IReadOnlyList<string> ListVanilla()
		{
			if (cached != null && cached.Count > 0)
			{
				ScanLivePlaylist(cached);
				cached.Sort(StringComparer.OrdinalIgnoreCase);
				return cached;
			}

			cached = new List<string>();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			ScanLivePlaylist(cached, seen);
			ScanHudGroups(cached, seen);
			cached.Sort(StringComparer.OrdinalIgnoreCase);
			return cached;
		}

		/// <summary>Playlist that owns <paramref name="cue"/> as its name or as a song, or null.</summary>
		internal static string PlaylistForCue(string cue)
		{
			if (string.IsNullOrEmpty(cue) || EncounterMusicRules.IsHudGroup(cue))
			{
				return null;
			}

			try
			{
				MasterAudio.Playlist named = MasterAudio.GrabPlaylist(cue, false);
				if (named != null && !string.IsNullOrEmpty(named.playlistName))
				{
					return named.playlistName;
				}

				List<MasterAudio.Playlist> all = MasterAudio.MusicPlaylists;
				if (all == null)
				{
					return null;
				}

				for (int i = 0; i < all.Count; i++)
				{
					MasterAudio.Playlist playlist = all[i];
					if (playlist == null || playlist.MusicSettings == null)
					{
						continue;
					}

					for (int s = 0; s < playlist.MusicSettings.Count; s++)
					{
						if (string.Equals(SongId(playlist.MusicSettings[s]), cue, StringComparison.OrdinalIgnoreCase))
						{
							return playlist.playlistName;
						}
					}
				}
			}
			catch (Exception)
			{
			}

			return null;
		}

		/// <summary>Playlist and song whose name matches an authored vanilla cue, or false when none do.</summary>
		internal static bool TryFindSong(string cue, out string playlistName, out string songId)
		{
			playlistName = null;
			songId = null;
			if (string.IsNullOrEmpty(cue))
			{
				return false;
			}

			try
			{
				List<MasterAudio.Playlist> all = MasterAudio.MusicPlaylists;
				if (all == null)
				{
					return false;
				}

				for (int i = 0; i < all.Count; i++)
				{
					MasterAudio.Playlist playlist = all[i];
					if (playlist == null || playlist.MusicSettings == null)
					{
						continue;
					}

					for (int s = 0; s < playlist.MusicSettings.Count; s++)
					{
						string id = SongId(playlist.MusicSettings[s]);
						if (string.IsNullOrEmpty(id) || !EncounterMusicRules.CueMatchesTrack(cue, id))
						{
							continue;
						}

						playlistName = playlist.playlistName;
						songId = id;
						return true;
					}
				}
			}
			catch (Exception)
			{
			}

			return false;
		}

		/// <summary>Loads a HUD music prefab from the sounds bundle, or null.</summary>
		internal static GameObject LoadHudPrefab(string cue)
		{
			if (string.IsNullOrEmpty(cue))
			{
				return null;
			}

			AssetBundle bundle = EnsureSoundsBundle();
			if (bundle == null)
			{
				return null;
			}

			try
			{
				return bundle.LoadAsset<GameObject>(cue);
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>AudioClips on a HUD music prefab and optional live clone.</summary>
		internal static List<AudioClip> HudClips(string cue, GameObject liveRoot)
		{
			List<AudioClip> clips = new List<AudioClip>();
			HashSet<int> seen = new HashSet<int>();
			CollectClips(LoadHudPrefab(cue), clips, seen);
			CollectClips(liveRoot, clips, seen);
			CollectBundleClips(cue, clips, seen);
			CollectLoadedClips(cue, clips, seen);
			return clips;
		}

		private static void CollectBundleClips(string cue, List<AudioClip> clips, HashSet<int> seen)
		{
			AssetBundle bundle = EnsureSoundsBundle();
			if (bundle == null)
			{
				return;
			}

			string[] assets;
			try
			{
				assets = bundle.GetAllAssetNames();
			}
			catch (Exception)
			{
				return;
			}

			if (assets == null)
			{
				return;
			}

			for (int i = 0; i < assets.Length; i++)
			{
				string path = assets[i];
				string name = PrefabName(path);
				if (string.IsNullOrEmpty(name)
					|| name.IndexOf("DynamicSoundGroup", StringComparison.OrdinalIgnoreCase) >= 0
					|| !EncounterMusicRules.CueMatchesTrack(cue, name))
				{
					continue;
				}

				AudioClip clip;
				try
				{
					clip = bundle.LoadAsset<AudioClip>(path);
				}
				catch (Exception)
				{
					continue;
				}

				if (clip == null || !seen.Add(clip.GetInstanceID()))
				{
					continue;
				}

				clips.Add(clip);
			}
		}

		private static void CollectLoadedClips(string cue, List<AudioClip> clips, HashSet<int> seen)
		{
			AudioClip[] loaded;
			try
			{
				loaded = Resources.FindObjectsOfTypeAll<AudioClip>();
			}
			catch (Exception)
			{
				return;
			}

			if (loaded == null)
			{
				return;
			}

			for (int i = 0; i < loaded.Length; i++)
			{
				AudioClip clip = loaded[i];
				if (clip == null || string.IsNullOrEmpty(clip.name)
					|| !EncounterMusicRules.CueMatchesTrack(cue, clip.name)
					|| !seen.Add(clip.GetInstanceID()))
				{
					continue;
				}

				clips.Add(clip);
			}
		}

		private static void CollectClips(GameObject root, List<AudioClip> clips, HashSet<int> seen)
		{
			if (root == null || clips == null || seen == null)
			{
				return;
			}

			AudioSource[] sources = root.GetComponentsInChildren<AudioSource>(true);
			if (sources != null)
			{
				for (int i = 0; i < sources.Length; i++)
				{
					AudioClip clip = sources[i] != null ? sources[i].clip : null;
					if (clip == null || !seen.Add(clip.GetInstanceID()))
					{
						continue;
					}

					clips.Add(clip);
				}
			}

			DynamicGroupVariation[] variations = root.GetComponentsInChildren<DynamicGroupVariation>(true);
			if (variations == null)
			{
				return;
			}

			for (int i = 0; i < variations.Length; i++)
			{
				DynamicGroupVariation variation = variations[i];
				AudioClip clip = variation != null && variation.VarAudio != null
					? variation.VarAudio.clip
					: null;
				if (clip == null || !seen.Add(clip.GetInstanceID()))
				{
					continue;
				}

				clips.Add(clip);
			}
		}

		/// <summary>Sound-group names inside a HUD music prefab. Empty when the prefab is missing.</summary>
		internal static List<string> HudGroupNames(string cue)
		{
			List<string> names = new List<string>();
			if (string.IsNullOrEmpty(cue))
			{
				return names;
			}

			AssetBundle bundle = EnsureSoundsBundle();
			if (bundle == null)
			{
				return names;
			}

			GameObject prefab = null;
			try
			{
				prefab = bundle.LoadAsset<GameObject>(cue);
			}
			catch (Exception)
			{
				return names;
			}

			if (prefab == null)
			{
				return names;
			}

			DynamicSoundGroupCreator creator = prefab.GetComponent<DynamicSoundGroupCreator>();
			if (creator == null)
			{
				creator = prefab.GetComponentInChildren<DynamicSoundGroupCreator>(true);
			}

			if (creator == null || creator.GroupsToCreate == null)
			{
				return names;
			}

			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < creator.GroupsToCreate.Count; i++)
			{
				DynamicSoundGroup group = creator.GroupsToCreate[i];
				if (group == null)
				{
					continue;
				}

				string name = group.name;

				if (!string.IsNullOrEmpty(name) && seen.Add(name))
				{
					names.Add(name);
				}
			}

			return names;
		}

		private static void ScanLivePlaylist(List<string> into, HashSet<string> seen = null)
		{
			if (into == null)
			{
				return;
			}

			if (seen == null)
			{
				seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				for (int i = 0; i < into.Count; i++)
				{
					seen.Add(into[i]);
				}
			}

			try
			{
				MasterAudio.Playlist playlist = MasterAudio.GrabPlaylist(FightPlaylist, false);
				AppendPlaylistSongs(playlist, into, seen);
				List<MasterAudio.Playlist> all = MasterAudio.MusicPlaylists;
				if (all == null)
				{
					return;
				}

				for (int i = 0; i < all.Count; i++)
				{
					AppendPlaylistSongs(all[i], into, seen);
				}
			}
			catch (Exception)
			{
			}
		}

		private static void AppendPlaylistSongs(
			MasterAudio.Playlist playlist,
			List<string> into,
			HashSet<string> seen)
		{
			if (playlist == null || playlist.MusicSettings == null)
			{
				return;
			}

			for (int i = 0; i < playlist.MusicSettings.Count; i++)
			{
				string id = SongId(playlist.MusicSettings[i]);
				if (string.IsNullOrEmpty(id) || EncounterMusicRules.IsWav(id)
					|| EncounterMusicRules.IsStop(id) || !seen.Add(id))
				{
					continue;
				}

				into.Add(id);
			}
		}

		private static string SongId(MusicSetting song)
		{
			if (song == null)
			{
				return null;
			}

			if (!string.IsNullOrEmpty(song.alias))
			{
				return song.alias;
			}

			if (!string.IsNullOrEmpty(song.songName))
			{
				return song.songName;
			}

			if (song.clip != null && !string.IsNullOrEmpty(song.clip.name))
			{
				return song.clip.name;
			}

			return null;
		}

		private static void ScanHudGroups(List<string> into, HashSet<string> seen)
		{
			AssetBundle bundle = EnsureSoundsBundle();
			if (bundle == null)
			{
				return;
			}

			string[] assets;
			try
			{
				assets = bundle.GetAllAssetNames();
			}
			catch (Exception)
			{
				return;
			}

			if (assets == null)
			{
				return;
			}

			for (int i = 0; i < assets.Length; i++)
			{
				string name = PrefabName(assets[i]);
				if (string.IsNullOrEmpty(name)
					|| name.IndexOf(HudMusicToken, StringComparison.OrdinalIgnoreCase) < 0
					|| !seen.Add(name))
				{
					continue;
				}

				into.Add(name);
			}
		}

		private static AssetBundle EnsureSoundsBundle()
		{
			string id = AssetBundleIds.SOUNDS;
			AssetBundle bundle = AssetBundleManager.GetBundle(id);
			if (bundle != null)
			{
				return bundle;
			}

			foreach (AssetBundle loaded in AssetBundle.GetAllLoadedAssetBundles())
			{
				if (loaded != null && string.Equals(loaded.name, id, StringComparison.OrdinalIgnoreCase))
				{
					return loaded;
				}
			}

			try
			{
				return AssetBundleManager.LoadAssetBundle(id);
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static string PrefabName(string assetPath)
		{
			if (string.IsNullOrEmpty(assetPath))
			{
				return string.Empty;
			}

			string name = assetPath.Replace('\\', '/');
			int slash = name.LastIndexOf('/');
			if (slash >= 0 && slash + 1 < name.Length)
			{
				name = name.Substring(slash + 1);
			}

			int dot = name.LastIndexOf('.');
			return dot > 0 ? name.Substring(0, dot) : name;
		}
	}
}
