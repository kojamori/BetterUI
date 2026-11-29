// SPDX-FileCopyrightText: 2026 Luna Tomato
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace BetterUI.MenuWallpaper
{
    /// <summary>
    /// Mutes only game music based on Assembly-CSharp layout:
    /// - _Game.GameMusic.MuteMusic()
    /// - SFS.Audio.MusicPlaylistPlayer (source / StopPlaying / targetFadeVolume)
    /// Never touches SFX.
    /// </summary>
    internal static class GameMusicControl
    {
        private static bool _weMuted;
        private static bool _resolved;

        private static Type _gameMusicType;
        private static MethodInfo _muteMusicMethod;
        private static FieldInfo _spaceMusicField;
        private static FieldInfo _playingSpaceField;

        private static Type _playlistPlayerType;
        private static MethodInfo _stopPlaying;
        private static MethodInfo _startPlaying;
        private static FieldInfo _sourceField;
        private static FieldInfo _targetFadeField;
        private static FieldInfo _currentFadeField;

        private static readonly List<PlayerState> _savedPlayers = new List<PlayerState>();
        private static bool _savedSpaceMute;
        private static float _savedSpaceVol = 1f;
        private static bool _hadSpace;

        private static float _nextTick;

        private struct PlayerState
        {
            public object Player;
            public float TargetFade;
            public float CurrentFade;
            public bool SourceMute;
            public float SourceVolume;
            public bool WasPlaying;
        }

        public static void SyncWithWallpaperSound()
        {
            try
            {
                bool wantMute = WallpaperConfig.VideoSound
                    && WallpaperService.ShouldMuteGameMusic();
                if (wantMute)
                    MuteGameMusicOnly();
                else
                    RestoreGameMusicOnly();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] GameMusicControl: " + e.Message);
            }
        }

        public static void ForceMute()
        {
            try
            {
                _weMuted = false;
                MuteGameMusicOnly();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] ForceMute: " + e.Message);
            }
        }

        public static void Tick()
        {
            if (!WallpaperConfig.VideoSound) return;
            if (!WallpaperService.ShouldMuteGameMusic()) return;
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 0.35f;
            try
            {
                if (!_weMuted)
                    MuteGameMusicOnly();
                else
                    Reinforce();
            }
            catch { }
        }

        private static void MuteGameMusicOnly()
        {
            Resolve();
            bool ok = false;
            if (TryCallMuteMusic()) ok = true;
            if (TryMuteAllPlaylistPlayers()) ok = true;
            if (TryMuteSpaceMusic(true)) ok = true;
            if (ok)
                _weMuted = true;
            else
                Debug.LogWarning("[MenuWallpaper] Music mute: nothing applied (check GameMusic resolved log)");
        }

        private static void Reinforce()
        {
            TryCallMuteMusic();
            TryMuteAllPlaylistPlayers();
            TryMuteSpaceMusic(true);
        }

        private static void RestoreGameMusicOnly()
        {
            if (!_weMuted) return;
            foreach (PlayerState st in _savedPlayers)
            {
                try
                {
                    if (st.Player == null) continue;
                    if (_targetFadeField != null)
                        _targetFadeField.SetValue(st.Player, st.TargetFade);
                    if (_currentFadeField != null)
                        _currentFadeField.SetValue(st.Player, st.CurrentFade);
                    if (_sourceField != null)
                    {
                        object src = _sourceField.GetValue(st.Player);
                        SetAudioSource(src, st.SourceMute, st.SourceVolume);
                    }
                    if (st.WasPlaying && _startPlaying != null)
                        _startPlaying.Invoke(st.Player, null);
                }
                catch { }
            }
            _savedPlayers.Clear();
            TryMuteSpaceMusic(false);
            _weMuted = false;
        }

        private static bool TryCallMuteMusic()
        {
            if (_muteMusicMethod == null) return false;
            try
            {
                object inst = null;
                if (!_muteMusicMethod.IsStatic)
                {
                    inst = FindInstance(_gameMusicType);
                    if (inst == null) return false;
                }
                _muteMusicMethod.Invoke(inst, null);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] MuteMusic() failed: " + e.Message);
                return false;
            }
        }

        private static bool TryMuteAllPlaylistPlayers()
        {
            if (_playlistPlayerType == null) return false;
            bool any = false;
            try
            {
                Array players = FindObjects(_playlistPlayerType);
                if (players == null || players.Length == 0) return false;
                bool save = _savedPlayers.Count == 0;
                foreach (object player in players)
                {
                    if (player == null) continue;
                    if (save)
                    {
                        var st = new PlayerState { Player = player };
                        try
                        {
                            if (_targetFadeField != null)
                                st.TargetFade = (float)_targetFadeField.GetValue(player);
                            if (_currentFadeField != null)
                                st.CurrentFade = (float)_currentFadeField.GetValue(player);
                            if (_sourceField != null)
                            {
                                object src = _sourceField.GetValue(player);
                                ReadAudioSource(src, out st.SourceMute, out st.SourceVolume, out st.WasPlaying);
                            }
                        }
                        catch { }
                        _savedPlayers.Add(st);
                    }
                    try
                    {
                        if (_targetFadeField != null)
                            _targetFadeField.SetValue(player, 0f);
                        if (_currentFadeField != null)
                            _currentFadeField.SetValue(player, 0f);
                        if (_stopPlaying != null)
                            _stopPlaying.Invoke(player, null);
                        if (_sourceField != null)
                        {
                            object src = _sourceField.GetValue(player);
                            SetAudioSource(src, true, 0f);
                        }
                        any = true;
                    }
                    catch { }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] MusicPlaylistPlayer mute failed: " + e.Message);
            }
            return any;
        }

        private static bool TryMuteSpaceMusic(bool mute)
        {
            if (_spaceMusicField == null || _gameMusicType == null) return false;
            try
            {
                object gm = FindInstance(_gameMusicType);
                if (gm == null) return false;
                object src = _spaceMusicField.GetValue(gm);
                if (src == null) return false;
                if (mute)
                {
                    if (!_hadSpace)
                    {
                        ReadAudioSource(src, out _savedSpaceMute, out _savedSpaceVol, out _);
                        _hadSpace = true;
                    }
                    SetAudioSource(src, true, 0f);
                    if (_playingSpaceField != null)
                        _playingSpaceField.SetValue(gm, false);
                }
                else if (_hadSpace)
                {
                    SetAudioSource(src, _savedSpaceMute, _savedSpaceVol);
                    _hadSpace = false;
                }
                return true;
            }
            catch { return false; }
        }

        private static void ReadAudioSource(object src, out bool mute, out float volume, out bool playing)
        {
            mute = false; volume = 1f; playing = false;
            if (src == null) return;
            Type t = src.GetType();
            try
            {
                var mp = t.GetProperty("mute");
                var vp = t.GetProperty("volume");
                var pp = t.GetProperty("isPlaying");
                if (mp != null) mute = (bool)mp.GetValue(src, null);
                if (vp != null) volume = (float)vp.GetValue(src, null);
                if (pp != null) playing = (bool)pp.GetValue(src, null);
            }
            catch { }
        }

        private static void SetAudioSource(object src, bool mute, float volume)
        {
            if (src == null) return;
            Type t = src.GetType();
            try
            {
                var mp = t.GetProperty("mute");
                var vp = t.GetProperty("volume");
                if (mp != null) mp.SetValue(src, mute, null);
                if (vp != null) vp.SetValue(src, volume, null);
            }
            catch { }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _gameMusicType = FindType("_Game.GameMusic") ?? FindType("GameMusic");
                _playlistPlayerType = FindType("SFS.Audio.MusicPlaylistPlayer") ?? FindType("MusicPlaylistPlayer");

                if (_gameMusicType != null)
                {
                    const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
                    _muteMusicMethod = _gameMusicType.GetMethod("MuteMusic", bf, null, Type.EmptyTypes, null)
                        ?? _gameMusicType.GetMethod("MuteMusic", bf);
                    _spaceMusicField = _gameMusicType.GetField("spaceMusic", bf);
                    _playingSpaceField = _gameMusicType.GetField("playingSpaceMusic", bf);
                }

                if (_playlistPlayerType != null)
                {
                    const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                    _stopPlaying = _playlistPlayerType.GetMethod("StopPlaying", bf, null, Type.EmptyTypes, null);
                    _startPlaying = _playlistPlayerType.GetMethod("StartPlaying", bf, null, Type.EmptyTypes, null);
                    _sourceField = _playlistPlayerType.GetField("source", bf);
                    _targetFadeField = _playlistPlayerType.GetField("targetFadeVolume", bf);
                    _currentFadeField = _playlistPlayerType.GetField("currentFadeVolume", bf);
                }

                Debug.Log("[MenuWallpaper] Music API: GameMusic=" + (_gameMusicType != null)
                    + " MuteMusic=" + (_muteMusicMethod != null)
                    + " spaceMusic=" + (_spaceMusicField != null)
                    + " PlaylistPlayer=" + (_playlistPlayerType != null)
                    + " StopPlaying=" + (_stopPlaying != null)
                    + " source=" + (_sourceField != null));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] Resolve music API failed: " + e.Message);
            }
        }

        private static Type FindType(string name)
        {
            Type t = Type.GetType(name + ", Assembly-CSharp");
            if (t != null) return t;
            t = Type.GetType(name);
            if (t != null) return t;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    t = a.GetType(name);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        private static object FindInstance(Type t)
        {
            if (t == null) return null;
            Array arr = FindObjects(t);
            if (arr != null && arr.Length > 0) return arr.GetValue(0);
            return null;
        }

        private static Array FindObjects(Type t)
        {
            if (t == null) return null;
            try
            {
                foreach (var m in typeof(UnityEngine.Object).GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name != "FindObjectsByType" || !m.IsGenericMethodDefinition) continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 2)
                    {
                        try
                        {
                            var g = m.MakeGenericMethod(t);
                            object inactive = Enum.ToObject(ps[0].ParameterType, 0);
                            object sort = Enum.ToObject(ps[1].ParameterType, 0);
                            return g.Invoke(null, new[] { inactive, sort }) as Array;
                        }
                        catch { }
                    }
                }
            }
            catch { }
            try
            {
                var m = typeof(UnityEngine.Object).GetMethod("FindObjectsOfType", new[] { typeof(Type) });
                if (m != null)
                    return m.Invoke(null, new object[] { t }) as Array;
            }
            catch { }
            return null;
        }
    }
}
