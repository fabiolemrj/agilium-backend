namespace Agilium.Manager.Infrastructure.Legacy;

public sealed class LegacyConnectionUnavailableException : Exception
{
    public LegacyConnectionUnavailableException()
        : base("The configured legacy MySQL connection is unavailable.")
    {
    }
}
