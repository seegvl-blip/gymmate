namespace GymMate.Models;

public sealed record PhoneVerificationStartResult(
    bool Success, string? Error, string? Code, string? MaskedPhone)
{
    public static PhoneVerificationStartResult Ok(string code, string maskedPhone) =>
        new(true, null, code, maskedPhone);

    public static PhoneVerificationStartResult Fail(string error) =>
        new(false, error, null, null);
}

public sealed record PhoneVerificationResult(bool Success, string? Error)
{
    public static PhoneVerificationResult Ok() => new(true, null);
    public static PhoneVerificationResult Fail(string error) => new(false, error);
}
