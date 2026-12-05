namespace UniTask.SharedKernel;

public sealed record Currency
{
    public string Code { get; }

    public Currency(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Currency code cannot be empty.", nameof(code));
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        if (normalizedCode.Length != 3 || normalizedCode.Any(character => character is < 'A' or > 'Z'))
        {
            throw new ArgumentException("Currency code must contain three ASCII letters.", nameof(code));
        }

        Code = normalizedCode;
    }
}
