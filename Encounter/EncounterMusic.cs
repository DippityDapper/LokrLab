using System;
using System.Collections.Generic;
using DarkTonic.MasterAudio;
using HarmonyLib;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Utils;
using LokrModAPI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LokrLab.Encounter
{
	/// <summary>Plays encounter music: Lab WAVs through <see cref="ModAPI.Audio"/>, vanilla tracks through MasterAudio.</summary>
	/// <remarks>
	/// Encounter Creator Phase 26. Exclusive replace: a WAV cue stops the vanilla playlist so
	/// the two do not layer; a vanilla cue stops Lab WAV playback first. HUD groups (Main
	/// Theme and fight banks) play as sound groups after stopping the fight playlist; playlist
	/// songs start their owning playlist. Setup and Sandbox both arm this. <c>stop</c>
	/// silences both.
	/// </remarks>
	internal static class EncounterMusic
	{
		private static EncounterFileModel file;
		private static string folder;
		private static string currentCue;
		private static bool applying;
		private static HashSet<string> fired;

		private static string atlasFolder;
		private static string atlasCue;

		/// <summary>Starts default music for this embed.</summary>
		internal static void Arm(EncounterFileModel armedFile, string projectFolder)
		{
			ClearWatches();
			file = armedFile;
			folder = projectFolder ?? string.Empty;
			fired = new HashSet<string>(StringComparer.Ordinal);
			if (armedFile != null)
			{
				Play(armedFile.Music);
			}
		}

		/// <summary>Plays <paramref name="cue"/> now (Setup/Sandbox inspector) using <paramref name="projectFolder"/> for WAVs.</summary>
		internal static void Preview(string projectFolder, string cue)
		{
			if (!string.IsNullOrEmpty(projectFolder))
			{
				folder = projectFolder;
			}

			Play(cue);
		}

		/// <summary>Re-applies the last cue after vanilla starts the default Music playlist.</summary>
		/// <remarks>
		/// Fight load always <c>StartPlaylist("Music")</c>. Without this the authored cue is
		/// overwritten. Atlas load also starts a playlist; if watches were not cleared (forfeit
		/// never hits <c>CheckFightEnd</c>) this would steal atlas music. On the atlas scene,
		/// re-assert whatever atlas cue <see cref="ArmAtlas"/> armed (atlas-creator.md Phase 5) --
		/// empty/no cue instead stops any leftover Lab WAV and lets vanilla's own atlas playlist
		/// play, same as before this method knew about atlas music at all.
		/// </remarks>
		internal static void OnVanillaPlaylistStarted()
		{
			if (IsAtlasScene())
			{
				file = null;
				fired = null;
				if (EncounterMusicRules.HasCue(atlasCue))
				{
					folder = atlasFolder;
					Play(atlasCue);
				}
				else
				{
					StopLab();
					folder = null;
					currentCue = null;
				}

				return;
			}

			if (applying || file == null || !EncounterMusicRules.HasCue(currentCue))
			{
				return;
			}

			Play(currentCue);
		}

		/// <summary>
		/// Arms this atlas's own music cue (WAV, vanilla track, stop token, or empty), played
		/// immediately and re-asserted by <see cref="OnVanillaPlaylistStarted"/> whenever vanilla
		/// (re)starts its own atlas playlist. Call whenever the active atlas changes (scene load or
		/// a switch-arrow cycle) with the new atlas's own cue -- empty/null releases control back to
		/// vanilla's own atlas playlist. Independent of <see cref="Arm"/>/<see cref="Reset"/>'s fight
		/// state, atlas-creator.md Phase 5.
		/// </summary>
		internal static void ArmAtlas(string projectFolder, string cue)
		{
			atlasFolder = projectFolder ?? string.Empty;
			atlasCue = EncounterMusicRules.HasCue(cue) ? cue : null;
			if (atlasCue != null)
			{
				folder = atlasFolder;
				Play(atlasCue);
			}
			else
			{
				StopLab();
			}
		}

		/// <summary>Stops Lab and vanilla playlist music started by this fight, clears trigger watches, and drops the authored-floor sprite flag.</summary>
		internal static void Reset()
		{
			StopAll();
			ClearWatches();
			EncounterEnvironment.ClearAuthoredFloor();
		}

		private static void ClearWatches()
		{
			file = null;
			folder = null;
			currentCue = null;
			fired = null;
		}

		/// <summary>Plays a WAV, vanilla track, or stop token against the armed project folder.</summary>
		internal static void Play(string cue)
		{
			currentCue = cue ?? string.Empty;
			if (EncounterMusicRules.IsStop(cue))
			{
				StopAll();
				return;
			}

			if (!EncounterMusicRules.HasCue(cue))
			{
				return;
			}

			if (EncounterMusicRules.IsWav(cue))
			{
				PlayWav(cue);
				return;
			}

			PlayVanilla(cue);
		}

		/// <summary>No-op. Trigger hexes no longer play music; pocket wake does.</summary>
		internal static void Tick(Stage stage)
		{
		}

		/// <summary>Plays this pocket's wake music and consumes every trigger that names it so hex-walk cannot replay the cue.</summary>
		internal static void PlayForPocket(string pocketKey)
		{
			if (file == null || string.IsNullOrEmpty(pocketKey))
			{
				return;
			}

			EncounterPocketRules.MarkTriggersFired(file.Triggers, pocketKey, fired);
			string cue = EncounterPocketRules.MusicCue(file, pocketKey);
			if (cue != null)
			{
				Play(cue);
			}
		}

		private static void PlayWav(string cue)
		{
			string fullPath;
			if (!EncounterMusicRules.TryResolve(folder, cue, out fullPath))
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: missing WAV '" + cue + "'.");
				return;
			}

			AudioClip clip = null;
			try
			{
				clip = ModAPI.Assets.LoadAudioClip(fullPath);
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: could not load '" + fullPath + "': " + ex.Message);
				return;
			}

			if (clip == null)
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: WAV did not decode '" + fullPath + "'.");
				return;
			}

			clip.name = EncounterMusicRules.Label(cue);
			StopVanilla();
			ModAPI.Audio.PlayMusic(clip);
		}

		private static void PlayVanilla(string cue)
		{
			StopLab();
			if (EncounterMusicRules.IsHudGroup(cue))
			{
				PlayHudGroup(cue);
				return;
			}

			string playlist = EncounterMusicCatalog.PlaylistForCue(cue);
			try
			{
				applying = true;
				MasterAudio.PlaylistsMuted = false;
				if (!string.IsNullOrEmpty(playlist))
				{
					MasterAudio.StartPlaylist(playlist);
				}

				if (!string.Equals(playlist, cue, StringComparison.OrdinalIgnoreCase))
				{
					MasterAudio.TriggerPlaylistClip(cue);
				}
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: vanilla cue '" + cue + "' failed: " + ex.Message);
			}
			finally
			{
				applying = false;
			}
		}

		private static void PlayHudGroup(string cue)
		{
			EnsureHudGroup(cue);
			DynamicSoundGroupCreator creator = FindHudCreator(cue);
			EnsureItemsCreated(creator);
			GameObject live = creator != null ? creator.gameObject : null;

			string playlist;
			string song;
			if (EncounterMusicCatalog.TryFindSong(cue, out playlist, out song)
				&& TryTriggerPlaylist(playlist, song))
			{
				return;
			}

			List<AudioClip> clips = EncounterMusicCatalog.HudClips(cue, live);
			if (clips.Count > 0)
			{
				AudioClip clip = PreferKrlClip(clips);
				StopVanilla();
				ModAPI.Audio.PlayMusic(clip);
				LokrLabPlugin.Log.LogInfo("EncounterMusic: clip '" + clip.name + "'.");
				return;
			}

			if (TryPlayMatchingSoundGroup(cue) || TryPlayVariation(cue))
			{
				return;
			}

			LogHudMiss(cue, live, clips.Count);
		}

		private static void EnsureItemsCreated(DynamicSoundGroupCreator creator)
		{
			if (creator == null)
			{
				return;
			}

			System.Reflection.FieldInfo created = AccessTools.Field(typeof(DynamicSoundGroupCreator), "itemsCreated")
				?? AccessTools.Field(typeof(DynamicSoundGroupCreator), "_hasCreated");
			if (created != null)
			{
				object value = created.GetValue(creator);
				if (value is bool && (bool)value)
				{
					return;
				}
			}

			try
			{
				creator.CreateItems();
			}
			catch (Exception)
			{
			}
		}

		private static AudioClip PreferKrlClip(List<AudioClip> clips)
		{
			for (int i = 0; i < clips.Count; i++)
			{
				AudioClip clip = clips[i];
				if (clip != null && !string.IsNullOrEmpty(clip.name)
					&& clip.name.IndexOf("krl_music", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return clip;
				}
			}

			return clips[0];
		}

		private static bool TryTriggerPlaylist(string playlist, string song)
		{
			if (string.IsNullOrEmpty(song))
			{
				return false;
			}

			try
			{
				applying = true;
				MasterAudio.PlaylistsMuted = false;
				if (!string.IsNullOrEmpty(playlist))
				{
					MasterAudio.StartPlaylist(playlist);
				}

				if (MasterAudio.TriggerPlaylistClip(song))
				{
					LokrLabPlugin.Log.LogInfo("EncounterMusic: playlist '" + song + "'.");
					return true;
				}
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: playlist '" + song + "' failed: " + ex.Message);
			}
			finally
			{
				applying = false;
			}

			return false;
		}

		private static bool TryPlayVariation(string cue)
		{
			SoundGroupVariation[] variations = UnityEngine.Object.FindObjectsOfType<SoundGroupVariation>();
			if (variations == null)
			{
				return false;
			}

			for (int i = 0; i < variations.Length; i++)
			{
				SoundGroupVariation variation = variations[i];
				if (variation == null)
				{
					continue;
				}

				string name = variation.SoundGroupName;
				if (string.IsNullOrEmpty(name))
				{
					name = variation.name;
				}

				if (!EncounterMusicRules.CueMatchesTrack(cue, name)
					&& !EncounterMusicRules.CueMatchesTrack(cue, variation.ResFileName))
				{
					continue;
				}

				AudioClip clip = variation.VarAudio != null ? variation.VarAudio.clip : null;
				if (clip != null)
				{
					StopVanilla();
					ModAPI.Audio.PlayMusic(clip);
					LokrLabPlugin.Log.LogInfo("EncounterMusic: variation clip '" + clip.name + "'.");
					return true;
				}

				if (MasterAudio.SoundGroupExists(name))
				{
					MasterAudio.StopAllOfSound(name);
					MasterAudio.PlaySound(name, 1f, null, 0f, null, null, false, false);
					LokrLabPlugin.Log.LogInfo("EncounterMusic: variation group '" + name + "'.");
					return true;
				}
			}

			return false;
		}

		private static void LogHudMiss(string cue, GameObject live, int clipCount)
		{
			System.Text.StringBuilder text = new System.Text.StringBuilder();
			text.Append("EncounterMusic: no audio for '").Append(cue).Append("'");
			text.Append(" prefab=").Append(EncounterMusicCatalog.LoadHudPrefab(cue) != null);
			text.Append(" clone=").Append(live != null);
			text.Append(" clips=").Append(clipCount);
			text.Append(" ac=").Append(MonoSingleton<AudioController>.IsInstanceValid);
			try
			{
				List<MasterAudio.Playlist> all = MasterAudio.MusicPlaylists;
				text.Append(" playlists=");
				if (all == null)
				{
					text.Append("null");
				}
				else
				{
					text.Append(all.Count);
					for (int i = 0; i < all.Count && i < 8; i++)
					{
						MasterAudio.Playlist playlist = all[i];
						if (playlist == null)
						{
							continue;
						}

						text.Append('[').Append(playlist.playlistName).Append(':');
						if (playlist.MusicSettings != null)
						{
							for (int s = 0; s < playlist.MusicSettings.Count && s < 6; s++)
							{
								if (s > 0)
								{
									text.Append(',');
								}

								text.Append(SongIdSafe(playlist.MusicSettings[s]));
							}
						}

						text.Append(']');
					}
				}
			}
			catch (Exception ex)
			{
				text.Append(" playlists-ex=").Append(ex.Message);
			}

			LokrLabPlugin.Log.LogWarning(text.ToString());
		}

		private static string SongIdSafe(MusicSetting song)
		{
			if (song == null)
			{
				return "?";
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

			return "?";
		}

		private static bool TryPlayMatchingSoundGroup(string cue)
		{
			try
			{
				List<string> live = MasterAudio.RuntimeSoundGroupNames;
				if (live == null)
				{
					return false;
				}

				for (int i = 0; i < live.Count; i++)
				{
					string name = live[i];
					if (string.IsNullOrEmpty(name) || !EncounterMusicRules.CueMatchesTrack(cue, name)
						|| !MasterAudio.SoundGroupExists(name))
					{
						continue;
					}

					MasterAudio.StopAllOfSound(name);
					MasterAudio.PlaySound(name, 1f, null, 0f, null, null, false, false);
					LokrLabPlugin.Log.LogInfo("EncounterMusic: sound group '" + name + "'.");
					return true;
				}
			}
			catch (Exception)
			{
			}

			return false;
		}

		private static DynamicSoundGroupCreator FindHudCreator(string cue)
		{
			DynamicSoundGroupCreator[] creators = UnityEngine.Object.FindObjectsOfType<DynamicSoundGroupCreator>();
			if (creators == null)
			{
				return null;
			}

			for (int i = 0; i < creators.Length; i++)
			{
				DynamicSoundGroupCreator creator = creators[i];
				if (creator == null)
				{
					continue;
				}

				string name = creator.name ?? string.Empty;
				int clone = name.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
				if (clone > 0)
				{
					name = name.Substring(0, clone);
				}

				if (EncounterMusicRules.CueMatchesTrack(cue, name))
				{
					return creator;
				}
			}

			return null;
		}

		private static void EnsureHudGroup(string cue)
		{
			if (string.IsNullOrEmpty(cue)
				|| cue.IndexOf("HUDMusic", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return;
			}

			if (!MonoSingleton<AudioController>.IsInstanceValid)
			{
				return;
			}

			try
			{
				MonoSingleton<AudioController>.Instance.LoadDynamicGroupAsset(cue);
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("EncounterMusic: could not load HUD group '" + cue + "': " + ex.Message);
			}
		}

		private static void StopAll()
		{
			StopLab();
			StopVanilla();
		}

		private static void StopLab()
		{
			if (ModAPI.Audio != null)
			{
				ModAPI.Audio.StopMusic();
			}
		}

		private static void StopVanilla()
		{
			try
			{
				MasterAudio.StopPlaylist();
			}
			catch (Exception)
			{
			}
		}

		/// <summary>True when the loaded scene is the atlas table, where Lab fight music must not keep playing.</summary>
		private static bool IsAtlasScene()
		{
			Scene scene = SceneManager.GetActiveScene();
			return scene.IsValid()
				&& string.Equals(scene.name, "krlegendsatlasscreen", StringComparison.OrdinalIgnoreCase);
		}
	}
}
