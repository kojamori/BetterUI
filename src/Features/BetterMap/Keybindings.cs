using BetterKeybinds;
using UnityEngine;

namespace BetterUI.Features.BetterMap;

public partial class BetterUIKeybindings
{
    // ReSharper disable FieldCanBeMadeReadOnly.Global    
    // ReSharper disable once MemberCanBePrivate.Global
    public CustomKey ToggleMover = LShift(KeyCode.Plus);
    public CustomKey MoverUp = KeyCode.W;
    public CustomKey MoverDown = KeyCode.S;
    public CustomKey MoverLeft = KeyCode.A;
    public CustomKey MoverRight = KeyCode.D;
    public CustomKey MoverTurnLeft = KeyCode.Q;
    public CustomKey MoverTurnRight = KeyCode.E;
    public CustomKey MoverIncreaseSpeed = KeyCode.R;
    public CustomKey MoverDecreaseSpeed = KeyCode.F;
    public CustomKey MoverToggleRotationSpeed = KeyCode.T;
    
    private void RocketMover_CreateUI()
    {
        CreateUI_Text(RocketMover.Entrypoint.DisplayName);
        
        CreateUI_Keybinding(ToggleMover, Clone(ToggleMover), "Toggle Rocket Mover");
        
        CreateUI_Keybinding(MoverUp, Clone(MoverUp), "Translate Up");
        CreateUI_Keybinding(MoverDown, Clone(MoverDown), "Translate Down");
        CreateUI_Keybinding(MoverLeft, Clone(MoverLeft), "Translate Left");
        CreateUI_Keybinding(MoverRight, Clone(MoverRight), "Translate Right");
        
        CreateUI_Keybinding(MoverTurnLeft, Clone(MoverTurnLeft), "Turn Left");
        CreateUI_Keybinding(MoverTurnRight, Clone(MoverTurnRight), "Turn Right");
        
        CreateUI_Keybinding(MoverIncreaseSpeed, Clone(MoverIncreaseSpeed), "Increase Translation Speed (Hold)");
        CreateUI_Keybinding(MoverDecreaseSpeed, Clone(MoverDecreaseSpeed), "Decrease Translation Speed (Hold)");
        
        CreateUI_Keybinding(MoverToggleRotationSpeed, Clone(MoverToggleRotationSpeed), "Toggle Rotation Speed");
    }

    private static void RocketMover_OnWorldSceneLoaded()
    {
        AddOnKeyDown_World(Instance.ToggleMover, Mover.Instance.OnToggleMover);
        
        AddOnKeyDown_World(Instance.MoverUp, Mover.Instance.OnMoverUp);
        AddOnKeyDown_World(Instance.MoverDown, Mover.Instance.OnMoverDown);
        AddOnKeyDown_World(Instance.MoverLeft, Mover.Instance.OnMoverLeft);
        AddOnKeyDown_World(Instance.MoverRight, Mover.Instance.OnMoverRight);
        
        AddOnKeyDown_World(Instance.MoverTurnLeft, Mover.Instance.OnMoverTurnLeft);
        AddOnKeyDown_World(Instance.MoverTurnRight, Mover.Instance.OnMoverTurnRight);
        
        AddOnKeyDown_World(Instance.MoverIncreaseSpeed, Mover.Instance.OnMoverIncreaseSpeed);
        AddOnKeyDown_World(Instance.MoverDecreaseSpeed, Mover.Instance.OnMoverDecreaseSpeed);
        
        AddOnKeyDown_World(Instance.MoverToggleRotationSpeed, Mover.Instance.OnMoverToggleRotationSpeed);
    }
}