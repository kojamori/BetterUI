using System.Reflection;
using HarmonyLib;
using JetBrains.Annotations;
using SFS.UI.ModGUI;
using UnityEngine;
using UnityEngine.UI;

namespace BetterUI.Patches;


// This patch adds scrolling to the mod settings menu side navigation bar provided by UI Tools.

[HarmonyPatch]
public static class ConfigurationWindowEnablePatch
{
    [UsedImplicitly]
    private static MethodBase TargetMethod() =>
        AccessTools.Method("UITools.ConfigurationWindow:Enable");
    
    [UsedImplicitly]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void Postfix(object __instance)
    {
        Box categoriesBox = Traverse.Create(__instance)
            .Field("categoriesButtonsBox")
            .GetValue<Box>();
        
        RectTransform content = categoriesBox.gameObject.GetComponent<RectTransform>();
        
        if (content.parent.GetComponent<ScrollRect>() != null)
            return;
        
        Transform parent = content.parent;
        int index = content.GetSiblingIndex();

        var obj = new GameObject(
            "Categories Scroll View [BetterUI]",
            typeof(RectTransform),
            typeof(Image),
            typeof(RectMask2D),
            typeof(ScrollRect)
        );

        RectTransform viewport = obj.GetComponent<RectTransform>();
        viewport.SetParent(parent, false);
        viewport.SetSiblingIndex(index);
        viewport.sizeDelta = new Vector2(200, 1100);
        obj.GetComponent<Image>().color = Color.clear;

        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;

        var scroll = obj.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 25f;
    }
}