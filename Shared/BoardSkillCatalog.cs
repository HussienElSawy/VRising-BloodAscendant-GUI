namespace BloodAscendant.Shared;

internal enum BoardSkillSide { Offensive, Defensive }
internal sealed record BoardSkillDefinition(int Id, BoardSkillSide Side, string Name, string Boss,
    int AbilityGroupGuid, string Description);

internal static class BoardSkillCatalog
{
    internal const int MaximumSkillId = 30;
    internal const int MaximumSkillMask = (1 << MaximumSkillId) - 1;

    internal static bool IsSocketNode(int id) => id is 13 or 38;

    internal static IReadOnlyList<BoardSkillDefinition> All { get; } = Array.AsReadOnly(new[]
    {
        new BoardSkillDefinition(1, BoardSkillSide.Offensive, "Blood Bolt Swarm", "Dracula", 797450963, "Waves of blood projectiles at double their native travel speed."),
        new BoardSkillDefinition(2, BoardSkillSide.Offensive, "Holy Blade Tempest", "Solarus", -1852467646, "Spinning radiant blades."),
        new BoardSkillDefinition(3, BoardSkillSide.Offensive, "Chaos Breath", "Talzur", -627924949, "A sweeping cone of chaos."),
        new BoardSkillDefinition(4, BoardSkillSide.Offensive, "Avalanche", "Terrorclaw", 151283351, "Falling ice and boulders."),
        new BoardSkillDefinition(6, BoardSkillSide.Offensive, "Fire Spinner", "Mairwyn", 1217615468, "Rotating fire projectiles."),
        new BoardSkillDefinition(8, BoardSkillSide.Offensive, "Exploding Mushrooms", "Matka", 1603735911, "Delayed mushroom explosions."),
        new BoardSkillDefinition(10, BoardSkillSide.Offensive, "Homing Energy Orbs", "Voltatia", -1733128159, "Tracking energy projectiles."),
        new BoardSkillDefinition(12, BoardSkillSide.Offensive, "Captain's Blade Storm", "Octavian", -213757827, "A spinning-blade attack."),
        new BoardSkillDefinition(22, BoardSkillSide.Offensive, "Veil of Bats", "Dracula", 1270706044, "An offensive bat swarm from Dracula's attack kit."),
        new BoardSkillDefinition(25, BoardSkillSide.Offensive, "Ring of Blood", "Dracula", -7407393, "Dracula's expanding blood-ring attack."),
        new BoardSkillDefinition(13, BoardSkillSide.Defensive, "Frostshield", "Vincent", 308360499, "A defensive frost shield."),
        new BoardSkillDefinition(14, BoardSkillSide.Defensive, "Mirror Shield", "Grethel", 890007919, "A projectile-reflection window."),
        new BoardSkillDefinition(15, BoardSkillSide.Defensive, "Wing Shield", "Gargoyle", 1460741503, "Folded-wing protection."),
        new BoardSkillDefinition(20, BoardSkillSide.Defensive, "Directional Energy Shield", "Tractor Beamer", 2100724308, "Frontal energy protection."),
        new BoardSkillDefinition(21, BoardSkillSide.Defensive, "Lightning Shield", "Adam", 1065629794, "An electric guard."),
        new BoardSkillDefinition(26, BoardSkillSide.Defensive, "Alchemist Barrier", "Blackfang Alchemist", 1628835400, "The alchemist's native protective barrier."),
        new BoardSkillDefinition(27, BoardSkillSide.Defensive, "Knight's Shield", "Shield Knight", -386968650, "A knight's directional shield."),
        new BoardSkillDefinition(28, BoardSkillSide.Defensive, "Heavy Bulwark", "Militia Heavy", 940440404, "The heavy militia unit's directional shield."),
        new BoardSkillDefinition(29, BoardSkillSide.Defensive, "Forward Barrier", "Angram the Purifier", -1672126097, "The purifier's forward barrier effects."),
        new BoardSkillDefinition(30, BoardSkillSide.Defensive, "Rear Barrier", "Angram the Purifier", -41022254, "The purifier's rear barrier effects.")
    });

    internal static bool IsAvailable(int id) => All.Any(skill => skill.Id == id);

    internal static bool IsAvailable(int id, BoardSkillSide side) => All.Any(skill => skill.Id == id && skill.Side == side);

    internal static BoardSkillDefinition Get(int id) =>
        All.FirstOrDefault(skill => skill.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id));

    internal static int SocketNode(BoardSkillSide side) => side switch
    {
        BoardSkillSide.Offensive => 13,
        BoardSkillSide.Defensive => 38,
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };
}
