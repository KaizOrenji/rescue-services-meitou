using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;

namespace RescueServices;

public sealed class RescueMod : IMod
{
    public void Initialize(ModContext context)
    {
        context.AddTranslations("rescue-services");
        var settings = new RescueSettings();
        context.AddSettings(settings);
        context.AddUi(new RescueMenu(context, settings));
        context.AddSystem("dispatch", build => new RescueDispatch(context, build.Find<FirstAidSystem>(), build.Find<AggroSystem>(), settings), SystemAnchor.End);
    }
}

public sealed class RescueSettings
{
    [Setting("Dispatch fee (Cats; zero is free)", Min = 0, Max = 500, Step = 25)]
    public int Fee { get; set; } = 25;
    internal int Price => Math.Clamp(Fee, 0, 500);
}

internal sealed record RequestFirstAid(CharacterId Patient, int Price = 0) : SimCommand;

internal sealed class RescueMenu(ModContext context, RescueSettings settings) : IUiExtension
{
    public string Id => "rescue-services";

    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    private IEnumerable<UiMenuVerb> Verbs(UiMenuContext menu)
    {
        var patient = menu.Target;
        if (!patient.IsPlayer || patient.Body is not { Dead: false, NeedsOrganicAid: true } ||
            patient.InCombat || !patient.CarriedBy.IsNone || patient.Prison is not null)
            return [];

        var id = patient.Id;
        int price = settings.Price;
        return [new UiMenuVerb(price == 0 ? context.Tr("Request first aid (free)") : context.Tr("Request first aid (dispatch: {1} Cats)", price),
            () => menu.Enqueue(new RequestFirstAid(id, price) { Tick = menu.Tick }))];
    }
}

internal sealed class RescueDispatch(ModContext text, FirstAidSystem? firstAid, AggroSystem? aggro, RescueSettings settings) : ITickSystem
{
    private const float Range = 120;
    private const double DispatchCooldownHours = .25;
    private readonly Dictionary<CharacterId, double> _cooldown = [];

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is RequestFirstAid request)
                Dispatch(world, request.Patient, request.Price);
    }

    private void Dispatch(World world, CharacterId patientId, int quotedPrice)
    {
        var table = world.Characters;
        if (firstAid is null || !table.TryResolveNext(patientId, out int patientSlot) || table.Next[patientSlot].Dormant ||
            table.Cold(patientSlot) is not { IsPlayer: true, Race: { } race, Medical: { Dead: false } body } patient ||
            patient.Faction != world.Player.Faction || patient.InCombat || patient.IsImprisoned || !patient.CarriedBy.IsNone ||
            body.FirstAidNeed(race, false, MathF.Max(1, MedicalState.BloodCapacity(race, patient.Stats?.Strength ?? 50,
                body.HasStatsObject, body.ScaleK, body.ScaleZ)), firstAid.Constants.ExtraBloodLossFromBodyparts) <= MedicalState.AidNeedFloor)
        {
            world.Post(text.Tr("This patient cannot receive first aid right now."));
            return;
        }

        foreach (var old in _cooldown.Where(pair => pair.Value <= world.GameHours).Select(pair => pair.Key).ToArray()) _cooldown.Remove(old);
        if (_cooldown.ContainsKey(patientId))
        {
            world.Post(text.Tr("A dispatch is already recent. Try again shortly."));
            return;
        }
        if (quotedPrice != settings.Price || !CanPay(world.Player.Money, quotedPrice))
        {
            world.Post(text.Tr("Dispatch fee changed or insufficient Cats."));
            return;
        }

        int chosen = -1;
        float bestDistance = Range * Range;
        Vector3 position = table.Next[patientSlot].Position;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            // An unloaded/dormant actor cannot currently carry out a dispatch or block a live responder.
            if (!table.Next[slot].Alive || table.Next[slot].Dormant || table.Cold(slot) is not { } candidate) continue;
            var task = (CharacterTask)table.Next[slot].Task;
            if (task == CharacterTask.Treat && candidate.TreatTarget == patientId && !candidate.TreatSplint)
            {
                world.Post(text.Tr("Someone is already tending to this patient."));
                return;
            }

            if (task is not (CharacterTask.Idle or CharacterTask.Wander or CharacterTask.Follow)) continue;

            float distance = Vector3.DistanceSquared(table.Next[slot].Position, position);
            if (distance > bestDistance || (distance == bestDistance && chosen >= 0) ||
                !CanRespond(world, slot, candidate, patientSlot, patient, firstAid.Relations))
                continue;

            bestDistance = distance;
            chosen = slot;
        }

        if (chosen < 0)
        {
            world.Post(text.Tr("No available medic nearby."));
            return;
        }

        var medic = table.IdOf(chosen);
        firstAid.Inputs(world, [new TreatOrder([medic], patientId) { Tick = world.Tick, Queued = true }]);
        if (table.Cold(chosen) is { } responder && responder.TreatTarget == patientId)
        {
            world.Player.Money -= quotedPrice;
            _cooldown[patientId] = world.GameHours + DispatchCooldownHours;
            world.Post(text.Tr("{1} is coming to give first aid.", responder.Name));
        }
        else
            world.Post(text.Tr("No available medic nearby."));
    }

    internal static bool CanPay(long cats, int price) => price >= 0 && cats >= price;

    private bool CanRespond(World world, int slot, CharacterCold candidate, int patientSlot, CharacterCold patient, FactionRelations? relations)
    {
        if (candidate is not { IsPlayer: false, Race: not null, Stats: not null,
                Medical: { Incapacitated: false } body, Inventory: { } inventory } ||
            CharacterFacts.Animal(candidate) || candidate.InCombat || candidate.SquadId < 0 ||
            candidate.InSomething != HeldState.None || !candidate.CarriedBy.IsNone || !candidate.Carrying.IsNone ||
            candidate.OrderQueue.Count != 0 || (!body.ArmWorks(true) && !body.ArmWorks(false)))
            return false;

        if (CharacterFacts.HostileToPlayer(relations, patient.Faction, candidate.Faction, false) ||
            CharacterFacts.RegardsEnemy(world, aggro?.Memory, relations, slot, candidate, patientSlot, patient))
            return false;

        return inventory.Items.Any(UsableKit) || inventory.Backpack?.Contents?.Items.Any(UsableKit) == true;
    }

    private static bool UsableKit(ItemInstance item) => item.Type == FcsRecordType.Item &&
        item.ItemFunction == ItemInfo.FirstAidKitFunction && item.Charges is > 0 and < 99999 && item.Quantity > 0;
}
