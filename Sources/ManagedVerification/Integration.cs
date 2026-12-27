using System.Numerics;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

internal static class Integration
{
    private static int _checks;

    public static void Run(string installPath, string staged, string language)
    {
        bool french = language == "fr_FR";
        Loc.Use(new GameLanguage(language, !french, null, null, null, null, null));
        ModList.UseNoMods();
        var install = GameInstall.Open(installPath);
        var db = GameDatabase.Load(LoadOrder.BaseGame(install));
        var levels = WorldLevelData.Load(install);
        var appearances = new GeneratedAppearances(db, install.Root);
        var data = PopulationData.Create(db, levels.Towns().ToArray(), appearances, level: levels.Level);
        var start = NewGameStart.Find(NewGameStart.LoadAll(db), "Wanderer")!;
        var modFile = Path.Combine(Path.GetFullPath(staged), "Rescue Services.mod");
        var walk = new OpenGroundWalkability((_, _) => 150);

        World? active = null;
        var modHost = ModHost.Load(new ModHostOptions([new ModInfo("Rescue Services", modFile, ModSource.Local)],
            db, data, () => active));
        Check(modHost.Mods.Count == 1 && modHost.Notices.Count == 0, "Stock ModHost loaded the package without notices");
        var ui = new UiHost();
        modHost.RegisterUi((extension, folder, catalog) => ui.Register(extension, folder, catalog));
        ui.Diagnostic += diagnostic => throw diagnostic.Error;

        using var world = Open();
        var (patientId, patient) = Player(world);
        long money = world.Player.Money;
        Vector3 origin = world.Characters.Next[patientId.Slot].Position;
        var firstAid = world.Systems.OfType<FirstAidSystem>().Single();
        string kitId = db.OfType(FcsRecordType.Item)
            .First(item => item.Ints.GetValueOrDefault("item function") == ItemInfo.FirstAidKitFunction &&
                item.Floats.GetValueOrDefault("charges") > 0).StringId;

        int friendly = Enumerable.Range(0, data.Relations.Count).First(id => id != patient.Faction);
        int enemy = Enumerable.Range(0, data.Relations.Count).First(id => id != patient.Faction && id != friendly);
        data.Relations.Set(friendly, patient.Faction, 0);
        data.Relations.Set(enemy, patient.Faction, -100);

        const string menuEn = "Request first aid (dispatch: 25 Cats)";
        string caption = french ? "Demander des premiers soins (déplacement : 25 Cats)" : menuEn;
        string unavailable = french ? "Aucun soigneur disponible à proximité." : "No available medic nearby.";
        string duplicate = french ? "Un déplacement vient d'être demandé. Réessayez bientôt." : "A dispatch is already recent. Try again shortly.";
        string rejected = french ? "Ce blessé ne peut pas recevoir de premiers soins pour le moment." :
            "This patient cannot receive first aid right now.";

        Check(!Menu(patientId).Any(row => row.Caption == caption), "Healthy player has no rescue verb");
        var body = patient.Medical!;
        var part = body.Parts.First(p => p.IsVital);
        part.Flesh -= 25;
        world.RunTick();
        Check(Menu(patientId).Single(row => row.Caption == caption) is not null, "Organic injury exposes the localized right-click verb");

        var (hostile, _) = Spawn("Hostile medic", 20, enemy, 90001);
        var (empty, _) = Spawn("Empty kit", 30, friendly, 90002, charges: 0);
        var (far, _) = Spawn("Distant medic", 210, friendly, 90003);
        Choose();
        world.RunTick();
        Check(world.TakeMessages().Contains(unavailable), "Hostile, empty-kit and out-of-range candidates cannot answer");
        Check(IdleForRescue(hostile) && IdleForRescue(empty) && IdleForRescue(far) && world.Player.Money == money,
            "An unsuccessful call issues no treatment and costs no Cats");

        var (medic, medicStart) = Spawn("Local medic", 65, friendly, 90004);
        var (other, _) = Spawn("Second medic", 95, friendly, 90005);
        world.RunTick();

        world.Player.Money=0; Choose(); world.RunTick();
        Check(IdleForRescue(medic)&&IdleForRescue(other)&&world.Player.Money==0,"Insufficient funds issue no order or charge");
        world.TakeMessages();world.Player.Money=money;
        Choose(); Choose();
        world.RunTick();
        string arrived = french ? "Local medic vient prodiguer les premiers soins." : "Local medic is coming to give first aid.";
        var messages = world.TakeMessages();
        Check(messages.Contains(arrived) && messages.Contains(duplicate), "Dispatch and duplicate rejection are localized");
        Check(world.Characters.Cold(medic.Slot)!.TreatTarget == patientId && IdleForRescue(other),
            "Only the nearest eligible medic receives the native treatment order");
        Check(Vector3.Distance(world.Characters.Next[medic.Slot].Position, medicStart) < 10 && part.Bandage == 0,
            "Dispatch does not teleport or bandage at a distance");

        for (int tick = 0; tick < 900 && part.Bandage <= 1; tick++) world.RunTick(publish: false);
        Check(Vector3.Distance(world.Characters.Next[medic.Slot].Position, medicStart) > 30 && part.Bandage > 1,
            "The native NPC path moves into treatment range and adds a real bandage");
        for (int tick = 0; tick < 900 && !IdleForRescue(medic); tick++) world.RunTick(publish: false);
        Check(IdleForRescue(medic) && world.Characters.Cold(medic.Slot)!.OrderQueue.Count == 0, "The native order exits after treatment");
        Check(world.Player.Money == money-25, "One accepted dispatch costs 25 Cats, not two");

        world.RunTick();
        Check(!Menu(patientId).Any(row => row.Caption == caption), "A bandaged wound no longer exposes the verb");

        body.Parts.First(p => p.IsVital).Flesh -= 25;
        world.RunTick();
        var stale = Menu(patientId).Single(row => row.Caption == caption);
        part.Bandage = part.MaxHp - part.Flesh;
        stale.Choose();
        world.RunTick();
        Check(world.TakeMessages().Contains(rejected), "Clicking a stale row revalidates the patient in the simulation");
        Check(!Menu(medic).Any(row => row.Caption == caption), "NPC character menus do not offer player rescue");
        Check(!world.TryTakeModFaultNotice(out _), "No mod simulation faults");
        part.Flesh -= 25;
        world.RunTick();
        var beforeCombat = Menu(patientId).Single(row => row.Caption == caption);
        patient.InCombat = true;
        beforeCombat.Choose();
        world.RunTick();
        Check(world.TakeMessages().Contains(rejected) && IdleForRescue(medic) && IdleForRescue(other),
            "A patient who starts fighting before dispatch does not receive a treatment order");
        patient.InCombat = false;
        using var nativeWorld = Open();
        var (nativePatientId, nativePatient) = Player(nativeWorld);
        long nativeMoney = nativeWorld.Player.Money;
        Vector3 nativeOrigin = nativeWorld.Characters.Next[nativePatientId.Slot].Position;
        var population = nativeWorld.Systems.OfType<PopulationSystem>().Single();
        int shek = population.FactionNamed("Shek Kingdom");
        var stockRecord = db.OfType(FcsRecordType.Character)
            .Where(item => item.Name.Contains("guard", StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.StringId, StringComparer.Ordinal)
            .First(item => item.GetReferences("inventory").Any(link => db.Find(link.TargetStringId) is { } held &&
                held.Ints.GetValueOrDefault("item function") == ItemInfo.FirstAidKitFunction &&
                held.Floats.GetValueOrDefault("charges") > 0));
        var nativeMedic = population.SpawnSandbox(nativeWorld, stockRecord.StringId,
            new Vector2(nativeOrigin.X + 55, nativeOrigin.Z), player: false, faction: shek);
        var nativeBody = nativePatient.Medical!;
        var nativePart = nativeBody.Parts.First(p => p.IsVital);
        nativePart.Flesh -= 25;
        nativeBody.KnockOut(90);
        nativeWorld.RunTick();
        Check(nativeWorld.Characters.Cold(nativeMedic.Slot)?.Inventory?.Items.Any(item =>
            item.ItemFunction == ItemInfo.FirstAidKitFunction && item.Charges > 0) == true,
            $"Stock NPC record {stockRecord.Name} spawns with its own usable first-aid kit");
        var nativeTarget = nativeWorld.Snapshot.Characters.Single(item => item.Id == nativePatientId);
        Check(nativeTarget.Down && nativeTarget.Body is { Dead: false, Unconscious: true },
            "Second fresh Wanderer is alive and unconscious");
        ui.CharacterMenuVerbs(new UiMenuContext(nativeTarget, [nativePatientId], Vector2.Zero, () => false,
            () => nativeWorld.Tick, nativeWorld.Commands.Enqueue)).Single(row => row.Caption == caption).Choose();
        for (int tick = 0; tick < 900 && nativePart.Bandage <= 1; tick++) nativeWorld.RunTick(publish: false);
        Check(nativePart.Bandage > 1 && nativeBody.Unconscious && nativeWorld.Player.Money == nativeMoney-25,
            "An equipped stock NPC gives first aid for the quoted dispatch fee to the unconscious Wanderer");

        Console.WriteLine($"PASS {_checks} — {language} — {typeof(ModHost).Assembly.GetName().Version}");

        World Open()
        {
            var systems = StandardSystems.Build(data, walk, new StandardSystemOptions
            {
                SynchronousPaths = true,
                Extensions = modHost.Simulation,
                Population = new PopulationSettings { Background = false }
            }).Systems;
            var opened = new World(new WorldSettings { Seed = 1 }, walk, systems);
            active = opened;
            systems.OfType<PopulationSystem>().Single().StartPlayer(opened, start);
            opened.TellReady(fromSave: false);
            opened.RunTick();
            return opened;
        }

        (CharacterId Id, Vector3 Position) Spawn(string name, float offset, int faction, int squadId, float? charges = null)
        {
            var inventory = new Inventory();
            var kit = firstAid.Items.Create(kitId)!;
            if (charges.HasValue) kit.Charges = charges.Value;
            if (!inventory.Add(kit)) throw new InvalidOperationException("Could not give the test medic a kit.");
            var stats = new CharacterStats();
            var npc = new CharacterCold
            {
                Name = name, Faction = faction, SquadId = squadId, Race = patient.Race, Stats = stats,
                Medical = MedicalState.Create(patient.Race!, stats.Strength), Inventory = inventory
            };
            Vector3 position = origin + new Vector3(offset, 0, 0);
            var id = world.Characters.Spawn(new CharacterHot
            {
                Position = position, MaxSpeed = 40, WalkSpeed = 15, Task = (byte)CharacterTask.Idle
            }, npc, world.Tick);
            world.Squads.Add(new Squad { Id = squadId, TemplateId = "rescue-test", Faction = faction, Leader = id, Members = { id } });
            return (id, position);
        }

        bool IdleForRescue(CharacterId id) => world.Characters.Cold(id.Slot)?.TreatTarget != patientId;

        IReadOnlyList<UiMenuVerb> Menu(CharacterId id)
        {
            var target = world.Snapshot.Characters.Single(item => item.Id == id);
            return ui.CharacterMenuVerbs(new UiMenuContext(target, [patientId], Vector2.Zero, () => false,
                () => world.Tick, world.Commands.Enqueue));
        }

        void Choose() => Menu(patientId).Single(row => row.Caption == caption).Choose();
    }

    private static (CharacterId Id, CharacterCold Character) Player(World world)
    {
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
            if (world.Characters.Next[slot].Alive && world.Characters.Cold(slot) is { IsPlayer: true, Race: not null, Medical: not null } player)
                return (world.Characters.IdOf(slot), player);
        throw new InvalidOperationException("Fresh Wanderer missing.");
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        Console.WriteLine($"OK   {message}");
        _checks++;
    }
}




