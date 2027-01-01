using System;
using System.Numerics;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using NChar = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace VenueNpcs;

public sealed unsafe class Actor
{
    private const ushort FirstSlot = 180, LastSlot = 199;
    private enum Step
    {
        Gone,
        Waiting,
        Drawing,
        Live
    }

    public readonly Npc Def;
    private Step step = Step.Gone;
    private ushort slot;
    private NChar* ptr;
    private int frames;
    private ushort idleSet;
    public string Status { get; private set; } = "not here";
    public bool Failed { get; private set; }
    public bool Live => step == Step.Live && Get() != null;
    public bool Exists => step != Step.Gone;

    public readonly string Identity;
    private readonly Mods mods;
    private bool modsOk;
    public int Index => Get() == null ? -1 : ptr->GameObject.ObjectIndex;

    public Actor(Npc def, string identity, Mods mods)
    {
        Def = def;
        Identity = identity;
        this.mods = mods;
    }

    private NChar* Get()
    {
        if (step == Step.Gone || ptr == null)
            return null;
        var com = ClientObjectManager.Instance();
        return com != null && com->GetObjectByIndex(slot) == ptr ? ptr : null;
    }

    public void Spawn()
    {
        if (step != Step.Gone || Failed)
            return;
        var com = ClientObjectManager.Instance();
        var me = (NChar*)GameObjectManager.Instance()->Objects.IndexSorted[0].Value;
        if (com == null || me == null || me->GameObject.DrawObject == null)
            return;
        uint got = uint.MaxValue;
        for (var i = FirstSlot; i <= LastSlot; i++)
            if (com->GetObjectByIndex(i) == null)
            {
                got = com->CreateBattleCharacter(i);
                break;
            }

        if (got is < FirstSlot or > LastSlot)
        {
            if (got <= ushort.MaxValue)
                com->DeleteObjectByIndex((ushort)got, 0);
            Fail("no free slot");
            return;
        }

        slot = (ushort)got;
        ptr = com->GetObjectByIndex(slot);
        if (ptr == null)
        {
            Fail("the game did not create it");
            return;
        }

        step = Step.Waiting;
        frames = 0;
        idleSet = 0;
        Status = "loading";

        ptr->CharacterSetup.CopyFromCharacter(me, CharacterSetupContainer.CopyFlags.WeaponHiding);
        SetName(me);
        ApplyLook();
        ptr->CharacterSetup.CopyFromCharacter(ptr, CharacterSetupContainer.CopyFlags.None);
        SetName(me);
        modsOk = mods.Apply(this);
        ApplyLook();
        Place(true);
        ptr->GameObject.TargetableStatus &= ~ObjectTargetableFlags.IsTargetable;
    }

    private void ApplyLook()
    {
        ref var d = ref ptr->DrawData;
        ulong main = 0, off = 0;
        if (Def.Look is { } l && Share.Valid(l))
        {
            fixed (CustomizeData* c = &d.CustomizeData)
                l.Customize.AsSpan().CopyTo(new Span<byte>(c, 26));
            for (var i = 0; i < 10; i++)
                d.EquipmentModelIds[i].Value = l.Gear[i];
            d.GlassesIds[0] = l.Glasses;
            d.IsHatHidden = false;
            d.IsVisorToggled = l.Visor;
            d.VieraEarsHidden = l.HideEars;
            main = l.MainHand;
            off = l.OffHand;
        }
        else if (Def.ShowWeapon)
        {
            main = d.Weapon(DrawDataContainer.WeaponSlot.MainHand).ModelId.Value;
            off = d.Weapon(DrawDataContainer.WeaponSlot.OffHand).ModelId.Value;
        }
        if (!Def.ShowWeapon)
            main = off = 0;
        d.LoadWeapon(DrawDataContainer.WeaponSlot.MainHand, new WeaponModelId { Value = main }, 0, 0, 0, 0, false);
        d.LoadWeapon(DrawDataContainer.WeaponSlot.OffHand, new WeaponModelId { Value = off }, 0, 0, 0, 0, false);
        d.IsWeaponHidden = !Def.ShowWeapon;
    }

    private void SetName(NChar* me)
    {
        ptr->GameObject.ObjectKind = ObjectKind.Pc;
        ptr->HomeWorld = me->HomeWorld;
        ptr->CurrentWorld = me->CurrentWorld;
        var n = ptr->GameObject.Name;
        n.Clear();
        var b = Encoding.UTF8.GetBytes(Identity);
        b.AsSpan(0, Math.Min(b.Length, 60)).CopyTo(n);
    }

    private void Place(bool first)
    {
        var o = &ptr->GameObject;
        if (first)
        {
            o->DefaultPosition = new(Def.X, Def.Y, Def.Z);
            o->DefaultRotation = Def.Turn;
        }

        var p = o->Position;
        if (first || MathF.Abs(p.X - Def.X) + MathF.Abs(p.Y - Def.Y) + MathF.Abs(p.Z - Def.Z) > 0.001f)
            o->SetPosition(Def.X, Def.Y, Def.Z);
        if (first || MathF.Abs(o->Rotation - Def.Turn) > 0.001f)
            o->SetRotation(Def.Turn);
    }

    public void Update()
    {
        if (step == Step.Gone)
            return;
        if (Get() == null)
        {
            step = Step.Gone;
            ptr = null;
            Status = "not here";
            return;
        }
        frames++;
        var o = &ptr->GameObject;
        switch (step)
        {
            case Step.Waiting:
                if (frames == 2 && !modsOk)
                    modsOk = mods.Apply(this);
                if (frames > 2 && o->IsReadyToDraw())
                {
                    o->EnableDraw();
                    step = Step.Drawing;
                    frames = 0;
                }
                else if (frames > 1800)
                {
                    Remove();
                    Fail("it never finished loading");
                }

                break;
            case Step.Drawing:
                if (o->DrawObject != null && o->DrawObject->IsVisible)
                {
                    step = Step.Live;
                    frames = 0;
                    Status = "here";
                }
                else if (frames > 1800)
                {
                    Remove();
                    Fail("it never appeared");
                }
                break;
            case Step.Live:
                o->TargetableStatus &= ~ObjectTargetableFlags.IsTargetable;
                Place(false);
                var want = Def.Idle == 0 ? (ushort)3 : Def.Idle;
                if (idleSet != want && frames > 15 && o->DrawObject != null)
                {
                    ptr->SetMode(CharacterModes.AnimLock, 0);
                    ptr->Timeline.BaseOverride = want;
                    ptr->Timeline.TimelineSequencer.PlayTimeline(want);
                    idleSet = want;
                }
                break;
        }
    }

    public nint Address => (nint)Get();
    public void Move(ushort move)
    {
        if (Live)
            ptr->Timeline.TimelineSequencer.PlayTimeline(move);
    }

    public void Say(string text, double seconds, ushort move)
    {
        if (!Live)
            return;
        ptr->YellBalloon.OpenBalloon(text, (float)seconds, false, 0, false, false, false, 25);
        if (move != 0)
            ptr->Timeline.TimelineSequencer.PlayTimeline(move);
    }

    public void Remove()
    {
        if (Get() != null)
        {
            mods.Release(this);
            ClientObjectManager.Instance()->DeleteObjectByIndex(slot, 0);
        }
        step = Step.Gone;
        ptr = null;
        Status = "not here";
    }

    public void Retry()
    {
        Remove();
        Failed = false;
    }

    private void Fail(string why)
    {
        Failed = true;
        Status = "failed: " + why;
    }

    public static Look? Capture(int index = 0)
    {
        var me = (NChar*)GameObjectManager.Instance()->Objects.IndexSorted[index].Value;
        if (me == null || me->GameObject.DrawObject == null
            || me->GameObject.DrawObject->Object.GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase)
            return null;
        var b = (CharacterBase*)me->GameObject.DrawObject;
        if (b->GetModelType() != CharacterBase.ModelType.Human)
            return null;
        var h = (Human*)b;
        var l = new Look
        {
            Customize = new byte[26],
            Gear = new ulong[10]
        };
        new Span<byte>(&h->Customize, 26).CopyTo(l.Customize);
        for (var i = 0; i < 10; i++)
            l.Gear[i] = h->EquipmentModels[i].Value;
        l.Glasses = me->DrawData.GlassesIds[0];
        l.Visor = me->DrawData.IsVisorToggled;
        l.HideEars = me->DrawData.VieraEarsHidden;
        l.MainHand = me->DrawData.Weapon(DrawDataContainer.WeaponSlot.MainHand).ModelId.Value;
        l.OffHand = me->DrawData.Weapon(DrawDataContainer.WeaponSlot.OffHand).ModelId.Value;
        return Share.Valid(l) ? l : null;
    }

    public static string? Where(uint territory)
    {
        var h = HousingManager.Instance();
        if (h != null && h->IsInside())
        {
            var id = h->GetCurrentIndoorHouseId();
            if (id.Id is 0 or ulong.MaxValue)
                return null;
            return $"H:{id.WorldId}:{id.TerritoryTypeId}:{id.WardIndex}:{(id.IsApartment ? $"A{id.ApartmentDivision}" : $"{id.PlotIndex}")}:{id.RoomNumber}";
        }
        return territory == 0 ? null : $"T:{territory}";
    }
}
