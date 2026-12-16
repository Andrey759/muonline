namespace Client.Main.Objects.Monsters
{
    // Chaos Castle: the players enter it in the Armor of Guardsman, and its monsters are guardsmen, too.
    // Each castle level has a pair of them: a melee one (even numbers from 162 and 426) and a ranged one,
    // which casts Energy Ball (odd numbers from 163 and 427). The names are the ones of the server.
    [NpcInfo(162, "Chaos Castle 1")] internal class ChaosCastleGuardsman162 : GuardsmanKnight { }
    [NpcInfo(163, "Chaos Castle 2")] internal class ChaosCastleGuardsman163 : GuardsmanArcher { }
    [NpcInfo(164, "Chaos Castle 3")] internal class ChaosCastleGuardsman164 : GuardsmanKnight { }
    [NpcInfo(165, "Chaos Castle 4")] internal class ChaosCastleGuardsman165 : GuardsmanArcher { }
    [NpcInfo(166, "Chaos Castle 5")] internal class ChaosCastleGuardsman166 : GuardsmanKnight { }
    [NpcInfo(167, "Chaos Castle 6")] internal class ChaosCastleGuardsman167 : GuardsmanArcher { }
    [NpcInfo(168, "Chaos Castle 7")] internal class ChaosCastleGuardsman168 : GuardsmanKnight { }
    [NpcInfo(169, "Chaos Castle 8")] internal class ChaosCastleGuardsman169 : GuardsmanArcher { }
    [NpcInfo(170, "Chaos Castle 9")] internal class ChaosCastleGuardsman170 : GuardsmanKnight { }
    [NpcInfo(171, "Chaos Castle 10")] internal class ChaosCastleGuardsman171 : GuardsmanArcher { }
    [NpcInfo(172, "Chaos Castle 11")] internal class ChaosCastleGuardsman172 : GuardsmanKnight { }
    [NpcInfo(173, "Chaos Castle 12")] internal class ChaosCastleGuardsman173 : GuardsmanArcher { }
    [NpcInfo(426, "Chaos Castle 13")] internal class ChaosCastleGuardsman426 : GuardsmanKnight { }
    [NpcInfo(427, "Chaos Castle 14")] internal class ChaosCastleGuardsman427 : GuardsmanArcher { }
}
