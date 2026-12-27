using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    // Commands are a closed set, and only this assembly (includePlatforms: Editor) sees the console.
    internal static class ShiftConsoleCommands
    {
        internal const string Help =
            "status    rooms    room <number> [branch]    boss 1|2|registrar    next    retry    clear\n" +
            "chrono [amount]    heal    drop med|chrono    reward    perks    perk <id>\n" +
            "crossfire    room forum|theatre|dispatch    templates    test <id> [variant]    weapons    equip <name> [rarity] [sight only]    help\n" +
            "legendary    legendary <id> (spawns a pickup)\n" +
            "Count from 1. Try: test tactical   Р Р†Р вЂљРЎС›   equip Severance Epic   Р Р†Р вЂљРЎС›   perk ExtendedBattery";

        internal static string Execute(string line)
        {
            var args = (line ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (args.Length == 0) return Help;
            var command = args[0].ToLowerInvariant();
            if (command == "help") return Help;
            if (command == "weapons")
                return "Equip by name: " + string.Join(", ", Enum.GetNames(typeof(WeaponId))) +
                    "\nRarity: " + string.Join(", ", Enum.GetNames(typeof(WeaponRarity))) +
                    "\nForce a single optic instead of rolling affixes: " +
                    string.Join(", ", Enum.GetValues(typeof(WeaponModifier)).Cast<WeaponModifier>().Where(m => WeaponModCatalog.Slot(m) == WeaponModSlot.Optic));

            if (!EditorApplication.isPlaying) return "Enter Play Mode and start a shift first.";
            var route = Object.FindFirstObjectByType<SectorRoute>();
            var director = Object.FindFirstObjectByType<TemporalDirector>();
            if (route == null || route.Plan == null || route.ActiveRoom == null || route.Progression?.Build == null ||
                director == null || director.ControlledPlayer == null || director.ControlledPlayer.Combat == null || director.Energy == null)
                return "No active shift. Choose Start Shift from the main menu.";

            var player = director.ControlledPlayer;
            var hp = player.Combat.Health;
            var energy = director.Energy;
            var build = route.Progression;
            switch (command)
            {
                case "status":
                    var motor = player.Motor;
                    var slope = motor.Grounded ? $"{Vector3.Angle(motor.Up, motor.ContactNormal):0.0}Р вЂ™Р’В°" : "air";
                    return $"Seed {build.Seed}   /   Room {route.RoomIndex + 1} of {route.RoomCount} Р вЂ™Р’В· {route.CurrentNode.Title}\n" +
                        $"HP {hp.Current}/{hp.Maximum}    Chrono {energy.Current:0.#}/{energy.Maximum:0.#}    {director.Mode}    Tick {director.SimulationTick}\n" +
                        $"{motor.Speed:0.0} m/s   /   {slope}   /   Up {motor.Up:F2}   /   {motor.Surface?.name ?? "no contact"}";
                case "rooms":
                    var list = new StringBuilder("Room / branch   Р вЂ™Р’В·   Campaign seed " + build.Seed);
                    for (var i = 0; i < route.Plan.Count; i++)
                    {
                        var rooms = route.Plan.At(i);
                        for (var j = 0; j < rooms.Count; j++)
                        {
                            var node = rooms[j];
                            list.Append($"\n{(node == route.CurrentNode ? "Р Р†РІР‚вЂњР’В¶" : " ")}  {i + 1:00} / {j + 1}    {node.Title}");
                        }
                    }

                    return list.ToString();
                case "perks":
                    return string.Join("\n", build.DebugDefinitions.Where(def => def != null).Select(def =>
                        $"{def.Id}   Р вЂ™Р’В·   {def.Rarity}   Р вЂ™Р’В·   {build.Build.Level(def.Id)}/{def.MaxLevel}"));
                case "legendary" when args.Length == 1:
                    var choices = route.DebugLegendaryWeapons;
                    return choices.Length == 0 ? "No legendary weapons available in this shift." :
                        "Spawn with legendary <id>:\n" + string.Join("\n", choices.Select(def =>
                            $"{def.Id}: {def.DisplayName} ({LegendaryArmory.Name(LegendaryArmory.SignatureOf(def.Id))})"));
                case "templates":
                    return string.Join("\n", route.DebugLibrary.Where(room => room != null).Select(room =>
                        $"{room.Id}   Р вЂ™Р’В·   {room.Title}   Р вЂ™Р’В·   {room.Variants.Length} variants"));
            }

            if (route.Orientation != null || route.Finished || !director.HasLivingPlayer || player.Suspended)
                return "Resume a live shift to change its state.";
            if (route.Transferring || route.InPassage || director.RewardSelection || director.Mode != TemporalMode.Normal)
                return "Finish the transition, reward or time ability first. Close the console to resume.";
            switch (command)
            {
                case "room" when args.Length == 2 && SameName(args[1], "forum"):
                    return Result(route.DebugTravelForum(), "Queued: Main Reception / Forum");
                case "room" when args.Length == 2 && SameName(args[1], "theatre"):
                    return Result(route.DebugTravelProgramme(1,4,82741), "Queued: Training Theatre");
                case "room" when args.Length == 2 && SameName(args[1], "dispatch"):
                    return Result(route.DebugTravelProgramme(2,2,99173), "Queued: Late Dispatch");
                case "room":
                    var branch = 1;
                    if (args.Length < 2 || args.Length > 3 || !int.TryParse(args[1], out var number) ||
                        number < 1 || number > route.Plan.Count ||
                        (args.Length == 3 && !int.TryParse(args[2], out branch)) || branch < 1 || branch > route.Plan.At(number - 1).Count)
                        return "Usage: room <number> [branch]. Type rooms to list destinations.";
                    return Travel(route, number - 1, branch - 1);
                case "boss" when args.Length == 2 && SameName(args[1], "registrar"):
                    return Result(route.DebugTravelRegistrar(), "Queued: Office of the Registrar (legacy).");
                case "boss" when args.Length == 2 && (args[1] == "1" || args[1] == "2"):
                    for (var i = 0; i < route.Plan.Count; i++)
                    {
                        var room = route.Plan.At(i)[0].Room;
                        if (args[1] == "1" ? room.Category == RoomCategory.Executor : room.Id == DeadAirArena.RoomId)
                            return Travel(route, i, 0);
                    }

                    return "That boss is not part of this route.";
                case "crossfire" when args.Length == 1:
                    return Result(route.DebugTravelCrossfire(),
                        "Queued: Dispatch / Split Angle. Right load wall to ceiling, or west steps to gallery. Try the other route with retry.");
                case "next" when args.Length == 1:
                    return Result(route.DebugNextRoom(), "Next room queued.");
                case "test" when args.Length == 2 || args.Length == 3:
                    var index = Array.FindIndex(route.DebugLibrary, r => r != null && SameName(r.Id, args[1]));
                    var variant = 1;
                    if (index < 0 || args.Length == 3 && !int.TryParse(args[2], out variant) ||
                        variant < 1 || variant > route.DebugLibrary[index].Variants.Length)
                        return "Usage: test <id> [variant]. Type templates to list authored rooms.";
                    return Result(route.DebugTravel(index, variant - 1), "Queued: " + route.DebugLibrary[index].Title);
                case "retry" when args.Length == 1:
                    return Result(route.DebugRestartRoom(), "Room reload queued.");
                case "clear" when args.Length == 1:
                    if (route.Current.Boss != null || route.Current.Registrar != null || route.Current.DeadAir != null) return "Clear is for ordinary encounters only.";
                    return Result(route.DebugClearRoom(), "Encounter advanced. Check the exit after resuming.");
                case "reward" when args.Length == 1:
                    return Result(route.DebugOffer(), "Perk draft opened.");
                case "heal" when args.Length == 1:
                    hp.Restore(hp.Maximum);
                    director.InvalidatePlayerFrame();
                    return $"HP {hp.Current}/{hp.Maximum}";
                case "chrono":
                    if (args.Length == 1) energy.Recharge();
                    else if (args.Length == 2 && int.TryParse(args[1], out var charge) && charge >= 0 && charge <= energy.Maximum)
                    {
                        energy.Recharge();
                        energy.Spend(energy.Maximum - charge);
                    }
                    else return $"Use chrono for a full refill or chrono 0Р Р†Р вЂљРІР‚Сљ{Mathf.FloorToInt(energy.Maximum)}.";
                    return $"Chrono {energy.Current:0.#}/{energy.Maximum:0.#}";
                case "drop" when args.Length == 2:
                    var pickup = args[1].ToLowerInvariant();
                    if (pickup != "med" && pickup != "chrono") return "Usage: drop med|chrono";
                    return Result(route.DebugLootRecovery(pickup == "chrono"), "Pickup placed ahead.");
                case "perk" when args.Length == 2:
                    var perk = Array.Find(build.DebugDefinitions, d => d != null && SameName(d.Id.ToString(), args[1]));
                    return perk == null ? "Unknown perk. Type perks for available IDs." :
                        Result(build.DebugGrant(perk), "Added " + perk.Title);
                case "legendary" when args.Length == 2:
                    var selected = Array.Find(route.DebugLegendaryWeapons, def => SameName(def.Id.ToString(), args[1]));
                    if (selected == null) return "Unknown legendary weapon. Type legendary for available IDs.";
                    return route.DebugSpawnLegendary(selected, build.Seed)
                        ? $"Pickup placed ahead: {selected.DisplayName}. Look at it and press E to pick it up."
                        : "No clear pickup spot ahead, or weapon pickups are unavailable here.";
                case "equip" when args.Length >= 2 && args.Length <= 4:
                    var rarity = WeaponRarity.Common;
                    if (!ByName(args[1], out WeaponId weapon) || (args.Length >= 3 && !ByName(args[2], out rarity)))
                        return "Unknown weapon or rarity. Type weapons for available names.";
                    var mask = 0;
                    if (args.Length == 4)
                    {
                        if (!ByName(args[3], out WeaponModifier sight) || WeaponModCatalog.Slot(sight) != WeaponModSlot.Optic)
                            return "Unknown sight. Type weapons for available names.";
                        mask = 1 << (int)sight;
                    }

                    if (!route.DebugLootWeapon(weapon, rarity, mask, build.Seed, true)) return "No equipment rack in this room.";
                    var instance = route.Weapon.Instance(route.Weapon.ActiveSlot);
                    return $"Equipped {weapon} Р вЂ™Р’В· {rarity} Р вЂ™Р’В· optic: {instance?.Optic}";
                default:
                    return "Unknown command or invalid arguments. Type help.";
            }
        }

        private static bool SameName(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        private static bool ByName<T>(string text, out T value) where T : struct, Enum =>
            Enum.TryParse(text, true, out value) && SameName(value.ToString(), text) && Enum.IsDefined(typeof(T), value);

        private static string Travel(SectorRoute route, int index, int branch)
        {
            var label = route.Plan.At(index)[branch].Title;
            return Result(route.DebugTravelCampaign(index, branch), "Queued: " + label);
        }

        private static string Result(bool ok, string detail) => ok ? detail : "Unavailable in this room or current state.";
    }
}
