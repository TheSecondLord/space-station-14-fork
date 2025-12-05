using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Audio;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Jittering;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.Scp914;
public abstract partial class SharedScp914System : EntitySystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly AccessReaderSystem _accessReader = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedAmbientSoundSystem _ambientSoundSystem = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedJitteringSystem _jitteringSystem = default!;
    [Dependency] private readonly INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<Scp914Component, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<Scp914Component, GetVerbsEvent<Verb>>(OnGetVerb);
        SubscribeLocalEvent<Scp914Component, StorageOpenAttemptEvent>(OnStorageOpenAttempt);
    }

    private void OnGetVerb(Entity<Scp914Component> ent, ref GetVerbsEvent<Verb> args)
    {
        var user = args.User;

        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract || args.Hands == null)
            return;

        if (Enum.GetNames<Scp914Setting>().Length < 2)
            return;

        var canaccess = (TryComp<AccessReaderComponent>(ent, out var access) &&
            _accessReader.IsAllowed(user, ent, access));

        foreach (var type in Enum.GetValues<Scp914Setting>())
        {
            var verbs = new Verb
            {
                Priority = 1,
                Category = VerbCategory.SelectType,
                Text = type.ToString(),
                Disabled = !canaccess || ent.Comp.Setting == type || ent.Comp.Activated,
                Message = canaccess ? null : Loc.GetString("scp914-component-no-access"),
                Impact = LogImpact.Low,
                DoContactInteraction = true,
                Act = () =>
                {
                    ent.Comp.Setting = type;
                    _popup.PopupClient(Loc.GetString("scp914-component-select-setting", ("setting", type.ToString())), user);
                    _audio.PlayPredicted(ent.Comp.SettingSound, ent, user);
                    _appearance.SetData(ent, Scp914Visuals.Setting, type);
                    Dirty(ent);
                },
            };
            args.Verbs.Add(verbs);
        }

        var canstart = (TryComp<EntityStorageComponent>(ent, out var entityStorageComp) &&
            entityStorageComp.Contents.ContainedEntities.Count != 0);

        var verb = new Verb
        {
            Text = Loc.GetString("item-toggle-activate"),
            Priority = 2,
            Disabled = !canaccess || ent.Comp.Activated || !canstart,
            Message = canaccess ? (!ent.Comp.Activated ? (canstart ? null :
                    Loc.GetString("scp914-component-no-input")) :
                    Loc.GetString("scp914-component-already-active")) :
                    Loc.GetString("scp914-component-no-access"),
            Impact = LogImpact.Medium,
            DoContactInteraction = true,
            Act = () => Activate(ent, user, ent.Comp),
        };
        args.Verbs.Add(verb);
    }

    private void OnExamined(Entity<Scp914Component> ent, ref ExaminedEvent args)
    {
        if (Enum.GetValues<Scp914Setting>().Length < 2)
            return;

        args.PushMarkup(Loc.GetString("scp914-component-examine-setting", ("setting", ent.Comp.Setting.ToString())));
    }

    private void OnStorageOpenAttempt(Entity<Scp914Component> ent, ref StorageOpenAttemptEvent args)
    {
        if (ent.Comp.Activated)
        {
            _popup.PopupClient(Loc.GetString("scp914-component-activated-interaction-fail"), args.User);
            args.Cancelled = true;
        }
    }

    private void Activate(Entity<Scp914Component> ent, EntityUid user, Scp914Component comp)
    {
        if (comp.Activated)
            return;

        _popup.PopupPredicted(Loc.GetString("scp914-component-activated"), ent, user, PopupType.Medium);
        _appearance.SetData(ent, Scp914Visuals.Output, Scp914Output.Closed);
        _ambientSoundSystem.SetAmbience(ent, true);
        if (_net.IsClient && _timing.IsFirstTimePredicted && TryComp<EntityStorageComponent>(ent, out var storagecomp))
            _audio.PlayPvs(storagecomp.CloseSound, ent);
        comp.Activated = true;
        comp.DurationEnd = _timing.CurTime + comp.Duration;
        _jitteringSystem.AddJitter(ent, -15, 50);
        Dirty(ent, comp);
    }

    private void Finish(Entity<Scp914Component> ent, EntityStorageComponent storagecomp)
    {
        ent.Comp.Activated = false;
        _appearance.SetData(ent, Scp914Visuals.Output, Scp914Output.Open);
        _ambientSoundSystem.SetAmbience(ent, false);
        if (_net.IsClient && _timing.IsFirstTimePredicted)
        {
            _audio.PlayPvs(storagecomp.OpenSound, ent);
            _audio.PlayPvs(ent.Comp.FinishSound, ent);
        }
        RemComp<JitteringComponent>(ent);

        if (storagecomp.Contents.Count > 0)
        {
            foreach (var content in storagecomp.Contents.ContainedEntities)
            {
                Modify(content);
                _container.Remove(content, storagecomp.Contents, destination: Transform(ent).Coordinates.Offset(ent.Comp.OutputOffset));
                break;  // Stop processing beyond the first entity because foreach breaks if I don't and there should only be 1 anyways
            }
        }
        Dirty(ent, ent.Comp);
    }

    private void Modify(EntityUid ent)
    {

    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<Scp914Component, EntityStorageComponent>();
        while (query.MoveNext(out var ent, out var comp, out var storagecomp))
        {
            if (!comp.Activated)
                continue;

            if (comp.DurationEnd < _timing.CurTime)
                Finish((ent, comp), storagecomp);
        }
    }
}
