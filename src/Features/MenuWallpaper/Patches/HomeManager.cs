// SPDX-FileCopyrightText: 2026 Luna Tomato
// SPDX-License-Identifier: MIT

using HarmonyLib;
using JetBrains.Annotations;

// ReSharper disable once CheckNamespace
namespace BetterUI.MenuWallpaper.Patches;

[HarmonyPatch(typeof(SFS.UI.HomeManager), "Start")]
public static class HomeManagerStartPatch
{
    [UsedImplicitly]
    // ReSharper disable once InconsistentNaming
    static void Postfix(SFS.UI.HomeManager __instance)
    {
        WallpaperService.OnHomeStart(__instance);
    }
}

