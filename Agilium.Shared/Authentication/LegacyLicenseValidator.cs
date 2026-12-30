using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Agilium.Shared.Authentication;

public sealed class LegacyLicenseValidator
{
    private const string KeyWord = "AaGiliUMSisTem@sTEmOmelHoRpDvD0M3rC@d0";
    private const string Alphabet =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzÁÀÂ" +
        "ÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÑáàâãäéèêëíìîïóòôõöúùûüñ0123456789.,!?;:+-/*()[]" +
        "{}%&$#@=_\"¤ºª°¹²³ØÆ§€£¥µ¶ÞþßÐð¢×øæ¬¦«»¡¼½¾®©¿<>±¸ýÿ ";

    public LegacyLicenseStatus Validate(LegacyLicenseData license, string application)
    {
        if (license is null)
        {
            return new LegacyLicenseStatus(false, false, false, LegacyLicenseResult.Missing);
        }

        if (!TryDecryptFields(license, out var k1, out var k2, out var k3,
                out var k4, out var k5, out var k6, out var k7, out var malformedField))
        {
            return new LegacyLicenseStatus(true, true, false, malformedField);
        }

        if (!TryParseLicenseSerial(k3, k7, out var serialCnpj,
                out var serialGuid, out var serialPdvs, out var serialValidity))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.InvalidSerialAuthorization);
        }

        var companyCnpj = DigitsOnly(license.CompanyTaxId);
        if (!string.Equals(companyCnpj, serialCnpj, StringComparison.Ordinal))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.CompanyTaxIdMismatch);
        }

        if (!string.Equals(k4, serialPdvs, StringComparison.Ordinal))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.AuthorizedPdvMismatch);
        }

        if (!string.Equals(k5, serialValidity, StringComparison.Ordinal))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.LicenseExpiryMismatch);
        }

        var expectedK6 = GenerateHash(
            license.Id,
            license.CompanyId,
            k1,
            k2,
            k3,
            k4,
            k5,
            k7);
        if (!FixedTimeHexEquals(k6, expectedK6))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.ChecksumMismatch);
        }

        if (!TryParseDate(k5, out var licenseExpiry))
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.LicenseExpiryMismatch);
        }

        var serverDate = license.ServerDate.Date;
        if (licenseExpiry.Date > serverDate)
        {
            if (application.Equals("MANAGER", StringComparison.OrdinalIgnoreCase))
            {
                var managerStatus = ValidateManagerPeriodicCache(license.PeriodicValidationDate, serverDate);
                if (!managerStatus.ValidationEnabled)
                {
                    return managerStatus;
                }
            }

            return new LegacyLicenseStatus(true, true, true, LegacyLicenseResult.Valid);
        }

        var graceDeadline = licenseExpiry.Date.AddDays(30);
        if (serverDate > graceDeadline)
        {
            return new LegacyLicenseStatus(true, true, false, LegacyLicenseResult.Expired);
        }

        if (application.Equals("MANAGER", StringComparison.OrdinalIgnoreCase))
        {
            var managerStatus = ValidateManagerPeriodicCache(license.PeriodicValidationDate, serverDate);
            if (!managerStatus.ValidationEnabled)
            {
                return managerStatus;
            }
        }

        return new LegacyLicenseStatus(true, true, true, LegacyLicenseResult.GracePeriod);
    }

    private LegacyLicenseStatus ValidateManagerPeriodicCache(
        string? periodicValidationDate,
        DateTime serverDate)
    {
        if (string.IsNullOrWhiteSpace(periodicValidationDate)
            || !TryParseDate(periodicValidationDate, out var cacheDate))
        {
            return new LegacyLicenseStatus(
                true,
                false,
                false,
                LegacyLicenseResult.ManagerPeriodicValidationInvalid);
        }

        if (cacheDate.Date >= serverDate.AddDays(-30))
        {
            return new LegacyLicenseStatus(
                true,
                true,
                true,
                LegacyLicenseResult.Valid);
        }

        return new LegacyLicenseStatus(
            true,
            false,
            false,
            LegacyLicenseResult.ManagerPeriodicValidationExpired);
    }

    private bool TryDecryptFields(
        LegacyLicenseData license,
        out string k1,
        out string k2,
        out string k3,
        out string k4,
        out string k5,
        out string k6,
        out string k7,
        out LegacyLicenseResult malformedField)
    {
        k1 = k2 = k3 = k4 = k5 = k6 = k7 = string.Empty;
        malformedField = LegacyLicenseResult.MalformedLicenseData;
        if (string.IsNullOrWhiteSpace(license.K1))
        {
            malformedField = LegacyLicenseResult.MissingK1;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K2))
        {
            malformedField = LegacyLicenseResult.MissingK2;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K3))
        {
            malformedField = LegacyLicenseResult.MissingK3;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K4))
        {
            malformedField = LegacyLicenseResult.MissingK4;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K5))
        {
            malformedField = LegacyLicenseResult.MissingK5;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K6))
        {
            malformedField = LegacyLicenseResult.MissingK6;
            return false;
        }
        if (string.IsNullOrWhiteSpace(license.K7))
        {
            malformedField = LegacyLicenseResult.MissingK7;
            return false;
        }

        k1 = MtXChangeDecode(license.K1);
        k2 = MtXChangeDecode(license.K2);
        k3 = MtXChangeDecode(license.K3);
        k4 = MtXChangeDecode(license.K4);
        k5 = MtXChangeDecode(license.K5);
        k6 = MtXChangeDecode(MtXChangeDecode(license.K6));
        k7 = MtXChangeDecode(license.K7);

        return true;
    }

    private static bool TryParseLicenseSerial(
        string serial,
        string authorization,
        out string cnpj,
        out string guid,
        out string pdvs,
        out string validity)
    {
        cnpj = guid = pdvs = validity = string.Empty;
        if (!string.Equals(
                authorization,
                GenerateAuthorization(serial),
                StringComparison.Ordinal))
        {
            return false;
        }

        var compact = serial.Replace("-", string.Empty);
        if (compact.Length != 32)
        {
            return false;
        }

        validity =
            compact.Substring(0, 1) +
            compact.Substring(8, 1) +
            compact.Substring(16, 1) +
            compact.Substring(24, 1);
        guid =
            compact.Substring(1, 3) +
            compact.Substring(9, 3) +
            compact.Substring(17, 2) +
            compact.Substring(25, 2);
        pdvs =
            compact.Substring(4, 1) +
            compact.Substring(12, 1) +
            compact.Substring(19, 1) +
            compact.Substring(27, 1);
        cnpj =
            compact.Substring(5, 3) +
            compact.Substring(13, 3) +
            compact.Substring(20, 4) +
            compact.Substring(28, 4);

        if (!int.TryParse(validity, NumberStyles.None, CultureInfo.InvariantCulture, out var validityCode)
            || !int.TryParse(pdvs, NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        if (!TryAddValidityDays(validityCode, out var validityDate))
        {
            return false;
        }

        validity = validityDate;
        return true;
    }

    private static bool TryAddValidityDays(int validityCode, out string validityDate)
    {
        validityDate = string.Empty;
        if (validityCode < 0)
        {
            return false;
        }

        var halfDays = validityCode / 2.0;
        if (halfDays % 1 != 0)
        {
            return false;
        }

        validityDate = new DateTime(2018, 6, 1)
            .AddDays((int)halfDays)
            .ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return true;
    }

    private static string GenerateAuthorization(string serial)
    {
        var parts = serial.Split('-');
        if (parts.Length != 4)
        {
            return string.Empty;
        }

        var result =
            WeightedTwoDigit(parts[1]) +
            WeightedTwoDigit(parts[0]) +
            WeightedTwoDigit(parts[3]) +
            WeightedTwoDigit(parts[2]);
        return result + WeightedTwoDigit(result);
    }

    private static string WeightedTwoDigit(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "00";
        }

        var weighted = WeightedSum(value);
        var text = weighted.ToString(CultureInfo.InvariantCulture);
        while (text.Length > 2)
        {
            var recalculated = WeightedSum(text);
            if (recalculated.ToString(CultureInfo.InvariantCulture) == text)
            {
                recalculated = 1;
            }
            text = recalculated.ToString(CultureInfo.InvariantCulture);
        }

        if (text.Length < 2)
        {
            text += "0";
        }

        return text;
    }

    private static int WeightedSum(string value)
    {
        var sum = 0;
        for (var i = 0; i < value.Length; i++)
        {
            if (!char.IsDigit(value[i]))
            {
                return -1;
            }
            sum += (value[i] - '0') * (i + 2);
        }
        return sum;
    }

    private static string GenerateHash(
        long idLicense,
        long idCompany,
        string k1,
        string k2,
        string k3,
        string k4,
        string k5,
        string k7)
    {
        var value =
            idLicense.ToString(CultureInfo.InvariantCulture) +
            idCompany.ToString(CultureInfo.InvariantCulture) +
            k1 + k2 + k3 + k4 + k5 + k7;
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool TryParseDate(string value, out DateTime date)
    {
        return DateTime.TryParseExact(
            value.Trim(),
            "dd/MM/yyyy",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }

    private static string DigitsOnly(string value)
    {
        return new string(value.Where(char.IsDigit).ToArray());
    }

    private static bool FixedTimeHexEquals(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(left),
                Convert.FromHexString(right));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string MtXChangeEncode(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var alphabetIndex = Alphabet.IndexOf(chars[i]);
            if (alphabetIndex < 0)
            {
                continue;
            }

            var keyChar = KeyWord[i % KeyWord.Length];
            var offset = keyChar - 64 + 1;
            var newIndex = alphabetIndex + 1 + offset;
            while (newIndex <= 0)
            {
                newIndex += Alphabet.Length;
            }
            while (newIndex > Alphabet.Length)
            {
                newIndex -= Alphabet.Length;
            }
            chars[i] = Alphabet[newIndex - 1];
        }
        return new string(chars);
    }

    private static string MtXChangeDecode(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var alphabetIndex = Alphabet.IndexOf(chars[i]);
            if (alphabetIndex < 0)
            {
                continue;
            }

            var keyChar = KeyWord[i % KeyWord.Length];
            var offset = keyChar - 64 + 1;
            var oneBasedIndex = alphabetIndex + 1 - offset;
            while (oneBasedIndex < 1)
            {
                oneBasedIndex += Alphabet.Length;
            }
            while (oneBasedIndex > Alphabet.Length)
            {
                oneBasedIndex -= Alphabet.Length;
            }
            chars[i] = Alphabet[oneBasedIndex - 1];
        }
        return new string(chars);
    }

    public static string EncodeForTest(string value) => MtXChangeEncode(value);
    public static string DecodeForTest(string value) => MtXChangeDecode(value);
    public static string GenerateAuthorizationForTest(string serial) => GenerateAuthorization(serial);
}
