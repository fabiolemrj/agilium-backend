namespace Agilium.Manager.API.Support;

public static class LegacyEmailValidator
{
    private const string SpecialCharacters = "!#$%?&*()+=`,;:<>~^/|[]{}'\"";

    public static bool IsValid(string value)
    {
        if (value.Length == 0)
        {
            return true;
        }

        var at = value.IndexOf('@', StringComparison.Ordinal);
        var dot = value.IndexOf('.', StringComparison.Ordinal);
        if (at < 0 || dot < 0)
        {
            return false;
        }

        if (at == 0
            || at == value.Length - 1
            || dot == 0
            || dot == value.Length - 1
            || value.Contains(' ', StringComparison.Ordinal)
            || value.EndsWith('.'))
        {
            return false;
        }

        if (Math.Abs(at - dot) == 1)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (SpecialCharacters.Contains(character, StringComparison.Ordinal))
            {
                return false;
            }
        }

        var atCount = 0;
        for (var index = 0; index < value.Length - 1; index++)
        {
            if (value[index] == '@')
            {
                atCount++;
            }

            if (value[index] == '.' && value[index + 1] == '.')
            {
                return false;
            }
        }

        if (atCount >= 2 || value[0] is '.' or '_' or '-')
        {
            return false;
        }

        if (IsAdjacentToAt(value, at, "com")
            || IsAdjacentToAt(value, at, "-")
            || IsAdjacentToAt(value, at, "_"))
        {
            return false;
        }

        return true;
    }

    private static bool IsAdjacentToAt(string value, int at, string token)
    {
        var position = value.IndexOf(token, StringComparison.Ordinal);
        return position >= 0 && Math.Abs(at - position) == 1;
    }
}
