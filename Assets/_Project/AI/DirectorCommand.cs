using Ship.Systems;

namespace Ship.AI
{
    public enum DirectorCommandKind { None, SeedFault }

    /// The director's only way to affect the world. The host executes it.
    public readonly struct DirectorCommand
    {
        public readonly DirectorCommandKind Kind;
        public readonly ZoneId Zone;

        DirectorCommand(DirectorCommandKind kind, ZoneId zone)
        {
            Kind = kind;
            Zone = zone;
        }

        public static readonly DirectorCommand None = new DirectorCommand(DirectorCommandKind.None, default);
        public static DirectorCommand SeedFault(ZoneId zone) => new DirectorCommand(DirectorCommandKind.SeedFault, zone);
    }
}
