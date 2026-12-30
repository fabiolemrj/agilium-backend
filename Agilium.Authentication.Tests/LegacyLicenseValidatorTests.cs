using System.Security.Cryptography;
using System.Text;
using Agilium.Shared.Authentication;

namespace Agilium.Authentication.Tests;

public sealed class LegacyLicenseValidatorTests
{
    [Fact]
    public void ValidLicenseReturnsValid()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: "31/12/2025");
        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.True(result.Valid);
        Assert.Equal(LegacyLicenseResult.Valid, result.Result);
    }

    [Fact]
    public void GracePeriodAtThirtyDaysIsAllowed()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2026, 1, 1),
            serverDate: new DateTime(2026, 1, 31),
            periodicValidationDate: null);
        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.True(result.Valid);
        Assert.Equal(LegacyLicenseResult.GracePeriod, result.Result);
    }

    [Fact]
    public void GracePeriodAtThirtyOneDaysIsRejected()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2026, 1, 1),
            serverDate: new DateTime(2026, 2, 1),
            periodicValidationDate: null);
        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.Expired, result.Result);
    }

    [Fact]
    public void DivergentCnpjIsInconsistent()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: null,
            companyTaxId: "11111111111111");
        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.CompanyTaxIdMismatch, result.Result);
    }

    [Fact]
    public void ManagerRequiresRecentPeriodicValidation()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 31),
            periodicValidationDate: "01/12/2025");
        var result = new LegacyLicenseValidator().Validate(license, "MANAGER");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.ManagerPeriodicValidationExpired, result.Result);
    }

    [Fact]
    public void MtXChangeRoundTripPreservesLegacyText()
    {
        const string value = "Áà CNPJ-1234567890";

        var encoded = LegacyLicenseValidator.EncodeForTest(value);
        Assert.NotEqual(value, encoded);
        Assert.Equal(value, LegacyLicenseValidator.DecodeForTest(encoded));
    }

    [Fact]
    public void MtXChangeWrapsIndicesAcrossLongInputWithoutThrowing()
    {
        var value = new string('A', 128);
        var encoded = LegacyLicenseValidator.EncodeForTest(value);

        Assert.Equal(value, LegacyLicenseValidator.DecodeForTest(encoded));
    }

    [Fact]
    public void DivergentK6IsInconsistent()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: null);
        license = license with
        {
            K6 = LegacyLicenseValidator.EncodeForTest(
                LegacyLicenseValidator.EncodeForTest("invalid-hash"))
        };

        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.ChecksumMismatch, result.Result);
    }

    [Fact]
    public void UppercaseK6HashIsAccepted()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: null);
        var hash = LegacyLicenseValidator.DecodeForTest(
            LegacyLicenseValidator.DecodeForTest(license.K6));
        license = license with
        {
            K6 = LegacyLicenseValidator.EncodeForTest(
                LegacyLicenseValidator.EncodeForTest(hash.ToUpperInvariant()))
        };

        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.True(result.Valid);
        Assert.Equal(LegacyLicenseResult.Valid, result.Result);
    }

    [Fact]
    public void EmptyLicenseFieldReturnsSpecificDiagnostic()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: null);
        license = license with { K5 = LegacyLicenseValidator.EncodeForTest(string.Empty) };

        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.MissingK5, result.Result);
    }

    [Fact]
    public void MissingKFieldReturnsSafeFieldDiagnostic()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 1),
            periodicValidationDate: null) with { K3 = string.Empty };

        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.MissingK3, result.Result);
    }

    [Fact]
    public void ManagerPeriodicCacheAtThirtyOneDaysIsExpired()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 31),
            periodicValidationDate: "01/01/2025");

        var result = new LegacyLicenseValidator().Validate(license, "MANAGER");

        Assert.False(result.Valid);
        Assert.Equal(LegacyLicenseResult.ManagerPeriodicValidationExpired, result.Result);
    }

    [Fact]
    public void PdvIgnoresManagerPeriodicValidationCache()
    {
        var license = CreateLicense(
            licenseExpiry: new DateTime(2027, 1, 1),
            serverDate: new DateTime(2026, 1, 31),
            periodicValidationDate: "01/01/2000");

        var result = new LegacyLicenseValidator().Validate(license, "PDV");

        Assert.True(result.Valid);
        Assert.Equal(LegacyLicenseResult.Valid, result.Result);
    }


    private static LegacyLicenseData CreateLicense(
        DateTime licenseExpiry,
        DateTime serverDate,
        string? periodicValidationDate,
        string companyTaxId = "12345678000199")
    {
        const long licenseId = 7;
        const long companyId = 1;
        const string guid = "1234567890";
        const string pdvs = "0002";
        var cnpj = "12345678000199";
        var validityCode = (int)(licenseExpiry.Date - new DateTime(2018, 6, 1)).TotalDays * 2;
        var validity = validityCode.ToString("0000");

        var compact = new char[32];
        Array.Fill(compact, '0');
        compact[0] = validity[0];
        compact[1] = guid[0];
        compact[2] = guid[1];
        compact[3] = guid[2];
        compact[4] = pdvs[0];
        compact[5] = cnpj[0];
        compact[6] = cnpj[1];
        compact[7] = cnpj[2];
        compact[8] = validity[1];
        compact[9] = guid[3];
        compact[10] = guid[4];
        compact[11] = guid[5];
        compact[12] = pdvs[1];
        compact[13] = cnpj[3];
        compact[14] = cnpj[4];
        compact[15] = cnpj[5];
        compact[16] = validity[2];
        compact[17] = guid[6];
        compact[18] = guid[7];
        compact[19] = pdvs[2];
        compact[20] = cnpj[6];
        compact[21] = cnpj[7];
        compact[22] = cnpj[8];
        compact[23] = cnpj[9];
        compact[24] = validity[3];
        compact[25] = guid[8];
        compact[26] = guid[9];
        compact[27] = pdvs[3];
        compact[28] = cnpj[10];
        compact[29] = cnpj[11];
        compact[30] = cnpj[12];
        compact[31] = cnpj[13];

        var serial = new string(compact);
        var serialWithHyphens =
            serial.Substring(0, 8) + "-" +
            serial.Substring(8, 8) + "-" +
            serial.Substring(16, 8) + "-" +
            serial.Substring(24, 8);

        var authorization = LegacyLicenseValidator.GenerateAuthorizationForTest(serialWithHyphens);
        var k1 = "K1";
        var k2 = "K2";
        var k3 = serialWithHyphens;
        var k4 = pdvs;
        var k5 = licenseExpiry.ToString("dd/MM/yyyy");
        var k7 = authorization;

        var hashValue =
            licenseId.ToString() +
            companyId.ToString() +
            k1 + k2 + k3 + k4 + k5 + k7;
        var hash = Convert.ToHexString(
            MD5.HashData(Encoding.UTF8.GetBytes(hashValue))).ToLowerInvariant();

        return new LegacyLicenseData(
            licenseId,
            companyId,
            companyTaxId,
            LegacyLicenseValidator.EncodeForTest(k1),
            LegacyLicenseValidator.EncodeForTest(k2),
            LegacyLicenseValidator.EncodeForTest(k3),
            LegacyLicenseValidator.EncodeForTest(k4),
            LegacyLicenseValidator.EncodeForTest(k5),
            LegacyLicenseValidator.EncodeForTest(LegacyLicenseValidator.EncodeForTest(hash)),
            LegacyLicenseValidator.EncodeForTest(k7),
            serverDate,
            periodicValidationDate);
    }
}
