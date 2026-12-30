namespace Agilium.PDV.Infrastructure.Legacy;

public sealed class PdvLegacyConnectionUnavailableException : Exception
{
    public PdvLegacyConnectionUnavailableException()
        : base("The legacy MySQL connection string is not configured.")
    {
    }
}
