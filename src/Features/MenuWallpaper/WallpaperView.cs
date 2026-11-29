// This file is code contributed by Luna Tomato
// Copyright (c) 2026 Luna Tomato
// Licensed under the MIT License
// SPDX-FileCopyrightText: 2026 Luna Tomato
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using BetterUI.MenuWallpaper.Utils;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace BetterUI.MenuWallpaper
{
    // Menu background: still image, GIF, or looping video
    public sealed class WallpaperView : MonoBehaviour
    {
        private RawImage image;
        private AspectRatioFitter fitter;

        private Texture2D texture;       
        private GifPump pump;
        private float nextFrameTime;

        private GameObject videoObject;
        private VideoPlayer video;
        private bool videoPrepared;
        private bool _pausedByFocus;
        private double _pauseTime;

        private bool waitingForFirstFrame;

        public Action<string> OnFailed;

        public string CurrentPath { get; private set; }

        public void Init(RawImage rawImage, AspectRatioFitter aspectFitter)
        {
            image = rawImage;
            fitter = aspectFitter;
            image.enabled = false;
        }

        public bool IsVideoPlaying()
        {
            try { return video != null && video.isPlaying; }
            catch { return false; }
        }

        public bool IsVideoWallpaper()
        {
            try { return video != null || videoObject != null; }
            catch { return false; }
        }

        /// <summary>Continue from the last frame after alt-tab (no reload from 0).</summary>
        public void ResumePlayback()
        {
            try
            {
                if (video == null) return;
                if (video.isPlaying)
                {
                    _pausedByFocus = false;
                    return;
                }
                if (!videoPrepared)
                {
                    string path = CurrentPath;
                    if (string.IsNullOrEmpty(path)) return;
                    string error;
                    Play(path, out error);
                    return;
                }

                ApplyVideoAudio();
                // seek back to where we paused
                try
                {
                    if (_pauseTime > 0.05 && video.canSetTime)
                        video.time = _pauseTime;
                }
                catch { }
                video.Play();
                _pausedByFocus = false;
                try { GameMusicControl.ForceMute(); } catch { }
                try { GameMusicControl.SyncWithWallpaperSound(); } catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] ResumePlayback: " + e.Message);
            }
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!WallpaperConfig.ResumeOnFocus) return;
            try
            {
                if (!focus)
                {
                    // leaving the game window — remember position, pause
                    if (video != null && videoPrepared && video.isPlaying)
                    {
                        try { _pauseTime = video.time; } catch { _pauseTime = 0; }
                        try { video.Pause(); } catch { }
                        _pausedByFocus = true;
                    }
                }
                else
                {
                    // back to the game — continue from saved time
                    if (_pausedByFocus || (video != null && videoPrepared && !video.isPlaying))
                        ResumePlayback();
                }
            }
            catch { }
        }

        public void ApplyVideoAudio()

        {
            if (video == null) return;
            try
            {
                bool on = WallpaperConfig.VideoSound;
                if (on)
                {
                    // If audio was disabled at prepare, restart so tracks become available
                    if (video.audioOutputMode != VideoAudioOutputMode.Direct || !videoPrepared)
                    {
                        string path = CurrentPath;
                        if (string.IsNullOrEmpty(path)) return;
                        string error;
                        Play(path, out error);
                        return;
                    }
                    if (video.audioTrackCount > 0)
                    {
                        float vol = Mathf.Clamp01(WallpaperConfig.VideoVolume);
                        video.EnableAudioTrack(0, true);
                        // volume first, then unmute — avoids a full-volume blip
                        video.SetDirectAudioVolume(0, vol);
                        video.SetDirectAudioMute(0, vol <= 0.001f);
                    }
                    try { GameMusicControl.ForceMute(); } catch { }
                }
                else
                {
                    if (video.audioTrackCount > 0)
                    {
                        video.SetDirectAudioMute(0, true);
                        video.SetDirectAudioVolume(0, 0f);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] ApplyVideoAudio: " + e.Message);
            }
            try { GameMusicControl.SyncWithWallpaperSound(); } catch { }
        }

        public void RefreshFit()
        {
            if (fitter == null || image == null || image.texture == null) return;
            float w = image.texture.width;
            float h = image.texture.height;
            fitter.aspectMode = WallpaperConfig.UseCoverMode()
                ? AspectRatioFitter.AspectMode.EnvelopeParent
                : AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = WallpaperConfig.GetAspectRatio(w, h);
        }

        private static bool IsVideoExtension(string ext)
        {
            switch (ext)
            {
                case ".mp4":
                case ".m4v":
                case ".mov":
                case ".webm":
                case ".avi":
                case ".wmv":
                case ".mpg":
                case ".mpeg":
                    return true;
                default:
                    return false;
            }
        }

        public bool Play(string path, out string error)
        {
            error = null;
            StopInternal();

            string ext = Path.GetExtension(path).ToLowerInvariant();
            try
            {
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg")
                {
                    PlayImage(path);
                }
                else if (ext == ".gif")
                {
                    PlayGif(path);
                }
                else if (ext == ".webp")
                {
                    error = "WebP isn't supported yet. Please use PNG, JPG, GIF or MP4.";
                    return false;
                }
                else if (IsVideoExtension(ext))
                {
                    PlayVideo(path);
                }
                else
                {
                    error = "Unsupported file type (" + ext + "). Please use PNG, JPG, GIF or MP4.";
                    return false;
                }
            }
            catch (Exception e)
            {
                StopInternal();
                image.enabled = false;
                error = "Couldn't open this file: " + e.Message;
                Debug.LogWarning("[MenuWallpaper] " + e);
                return false;
            }

            CurrentPath = path;
            return true;
        }

        public void Stop()
        {
            StopInternal();
            if (image != null) image.enabled = false;
        }

        private void PlayImage(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!TryLoadImage(tex, bytes))
            {
                Destroy(tex);
                throw new Exception("the image is damaged or in an unsupported format");
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            texture = tex;
            Show(tex, tex.width, tex.height);
        }

        // -------------------------------------------------------------------- GIF
        private void PlayGif(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Utils.GifDecoder decoder = new(bytes);
            int w = decoder.Width, h = decoder.Height;

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            texture = tex;

            if (decoder.FrameCount <= 1)
            {
                byte[] buf = new byte[w * h * 4];
                int delay;
                decoder.NextFrame(buf, out delay);
                tex.LoadRawTextureData(buf);
                tex.Apply(false, false);
                Show(tex, w, h);
            }
            else
            {
                pump = new GifPump(decoder, (long)w * h > 4L * 1024 * 1024 ? 3 : 4);
                nextFrameTime = 0f;
                waitingForFirstFrame = true;
                Show(tex, w, h);
                image.enabled = false;
            }
        }

        private void PlayVideo(string path)
        {
            videoObject = new GameObject("WallpaperVideo");
            videoObject.transform.SetParent(transform, false);

            video = videoObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.isLooping = true;
            video.skipOnDrop = true;
            video.waitForFirstFrame = true;
            video.renderMode = VideoRenderMode.APIOnly;
            video.source = VideoSource.Url;
            video.url = ToVideoUrl(path);

            if (WallpaperConfig.VideoSound)
            {
                video.audioOutputMode = VideoAudioOutputMode.Direct;
                video.controlledAudioTrackCount = 1;
            }
            else
            {
                video.audioOutputMode = VideoAudioOutputMode.None;
            }

            video.prepareCompleted += OnVideoPrepared;
            video.errorReceived += OnVideoError;
            video.loopPointReached += OnVideoLoopPoint;
            videoPrepared = false;
            waitingForFirstFrame = true;
            image.enabled = false;
            video.Prepare();
        }

        private static string ToVideoUrl(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("http:", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
                return path;
            string normalized = path.Replace('\\', '/');
            if (normalized.Length >= 2 && normalized[1] == ':')
                return "file:///" + normalized;
            return "file://" + normalized;
        }

        private void OnVideoPrepared(VideoPlayer vp)
        {
            if (vp != video) return;
            videoPrepared = true;
            vp.isLooping = true;

            // Set volume WHILE still muted so the first audible sample is already at the chosen level
            if (vp.audioTrackCount > 0)
            {
                try
                {
                    vp.EnableAudioTrack(0, true);
                    float vol = WallpaperConfig.VideoSound
                        ? Mathf.Clamp01(WallpaperConfig.VideoVolume)
                        : 0f;
                    vp.SetDirectAudioVolume(0, vol);
                    vp.SetDirectAudioMute(0, !WallpaperConfig.VideoSound || vol <= 0.001f);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[MenuWallpaper] pre-play audio: " + e.Message);
                }
            }

            // Mute game music before the first frame of wallpaper audio
            if (WallpaperConfig.VideoSound)
            {
                try { GameMusicControl.ForceMute(); } catch { }
            }

            vp.Play();
            try { GameMusicControl.SyncWithWallpaperSound(); } catch { }
        }

        private void OnVideoError(VideoPlayer vp, string message)
        {
            if (vp != video) return;
            Fail("Can't play this video (" + message + "). H.264 MP4 works best.");
        }

        private void OnVideoLoopPoint(VideoPlayer vp)
        {
            if (vp != video) return;
            RestartVideo(vp);
        }

        private static void RestartVideo(VideoPlayer vp)
        {
            if (vp == null) return;
            try
            {
                vp.isLooping = true;
                if (vp.canSetTime)
                    vp.time = 0;
                else
                    vp.frame = 0;
                if (!vp.isPlaying)
                    vp.Play();
            }
            catch
            {
                try
                {
                    vp.Stop();
                    vp.Play();
                }
                catch { }
            }
        }

        private void Show(Texture tex, float w, float h)
        {
            image.texture = tex;
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            image.color = Color.white;
            fitter.aspectMode = WallpaperConfig.UseCoverMode()
                ? AspectRatioFitter.AspectMode.EnvelopeParent
                : AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = WallpaperConfig.GetAspectRatio(w, h);
            image.enabled = true;
        }

        private void Fail(string message)
        {
            StopInternal();
            if (image != null) image.enabled = false;
            if (OnFailed != null) OnFailed(message);
        }

        private void LateUpdate()
        {
            // Stay behind menu buttons if the hierarchy is rebuilt
            if (transform.parent != null && transform.GetSiblingIndex() != 0)
                transform.SetAsFirstSibling();
        }

        private void Update()
        {
            try { GameMusicControl.Tick(); } catch { }

            if (pump != null)
            {
                if (pump.Error != null)
                {
                    Fail("GIF playback error: " + pump.Error);
                    return;
                }

                float now = Time.unscaledTime;
                if (now >= nextFrameTime)
                {
                    GifSlot slot = pump.TryTake();
                    if (slot != null)
                    {
                        texture.LoadRawTextureData(slot.data);
                        texture.Apply(false, false);
                        if (waitingForFirstFrame)
                        {
                            waitingForFirstFrame = false;
                            image.enabled = true;
                        }

                        float delay = slot.delayMs / 1000f;
                        if (nextFrameTime > 0f && now - nextFrameTime < 0.25f) nextFrameTime += delay;
                        else nextFrameTime = now + delay;

                        pump.Release(slot);
                    }
                }
            }

            if (video != null && videoPrepared)
            {
                // MP4 only: if playback stopped at the end, force restart (some clips ignore isLooping)
                // Skip when we paused on purpose (alt-tab) — resume from saved time instead
                if (!waitingForFirstFrame && !video.isPlaying && !_pausedByFocus)
                    RestartVideo(video);

                Texture vt = video.texture;
                if (vt != null)
                {
                    if (waitingForFirstFrame && video.frame > 0)
                    {
                        waitingForFirstFrame = false;
                        Show(vt, vt.width, vt.height);
                    }
                    else if (!waitingForFirstFrame && image.texture != vt)
                    {
                        image.texture = vt;
                    }
                }
            }
        }

        private void StopInternal()
        {
            if (pump != null)
            {
                pump.Stop();
                pump = null;
            }

            if (video != null)
            {
                video.prepareCompleted -= OnVideoPrepared;
                video.errorReceived -= OnVideoError;
                video.loopPointReached -= OnVideoLoopPoint;
                video.Stop();
            }
            if (videoObject != null) Destroy(videoObject);
            video = null;
            videoObject = null;
            videoPrepared = false;

            if (image != null) image.texture = null;
            if (texture != null)
            {
                Destroy(texture);
                texture = null;
            }

            waitingForFirstFrame = false;
            CurrentPath = null;
        }

        private void OnDestroy()
        {
            try { WallpaperService.NotifyViewDestroyed(this); } catch { }
            StopInternal();
        }

        private static bool TryLoadImage(Texture2D tex, byte[] bytes)
        {
            try
            {
                var m = typeof(Texture2D).GetMethod(
                    "LoadImage",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                    null,
                    new[] { typeof(byte[]), typeof(bool) },
                    null);
                if (m != null)
                    return (bool)m.Invoke(tex, new object[] { bytes, true });

                m = typeof(Texture2D).GetMethod(
                    "LoadImage",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                    null,
                    new[] { typeof(byte[]) },
                    null);
                if (m != null)
                    return (bool)m.Invoke(tex, new object[] { bytes });

                var t = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                var sm = t?.GetMethod(
                    "LoadImage",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null,
                    new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) },
                    null);
                if (sm != null)
                    return (bool)sm.Invoke(null, new object[] { tex, bytes, true });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MenuWallpaper] LoadImage failed: " + e.Message);
            }
            return false;
        }
    }
}
