using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using System.Numerics;

namespace Content.Shared.Scp914;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class Scp914Component : Component
{
    [DataField, AutoNetworkedField]
    public Scp914Setting Setting = Scp914Setting.Coarse;

    [DataField]
    public SoundPathSpecifier SettingSound = new("/Audio/Weapons/click.ogg");

    [DataField]
    public SoundPathSpecifier FinishSound = new("/Audio/Machines/ding.ogg");

    [DataField]
    public Vector2 OutputOffset = new(2.2f, -1.4f);

    [DataField, AutoNetworkedField]
    public bool Activated = false;

    [DataField, AutoNetworkedField]
    public TimeSpan Duration = TimeSpan.FromSeconds(8);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoNetworkedField, AutoPausedField]
    public TimeSpan DurationEnd;
}

[Serializable, NetSerializable]
public enum Scp914Visuals
{
    Setting,
    Output
}

/// <summary>
/// Selected output setting
/// </summary>
[Serializable, NetSerializable]
public enum Scp914Setting
{
    Coarse,
    Rough,
    Onetoone,
    Fine,
    Veryfine
}

[Serializable, NetSerializable]
public enum Scp914Output
{
    Closed,
    Open
}
