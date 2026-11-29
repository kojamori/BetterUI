using ModLoader;
using ModLoader.Helpers;

namespace BetterUI.Settings;

public partial class BetterUIKeybindings: ModKeybindings
{
    public static BetterUIKeybindings Instance { get; private set; }
    
    public static void LoadKeybindings()
    {
        Instance = SetupKeybindings<BetterUIKeybindings>(Entrypoint.Main.Instance);

        SceneHelper.OnWorldSceneLoaded += OnWorldSceneLoaded;
        SceneHelper.OnBuildSceneLoaded += OnBuildSceneLoaded;
    }

    private static void OnWorldSceneLoaded()
    {
        RocketMover_OnWorldSceneLoaded();
    }
    
    private static void OnBuildSceneLoaded()
    {
        
    }

    public override void CreateUI()
    {
        RocketMover_CreateUI();
    }
}