using DM.Domain.Core.Abstractions;
using CryptographicGenerator = System.Security.Cryptography.RandomNumberGenerator;

namespace DM.Infrastructure.Core.Randomness;

/// <inheritdoc />
/// <remarks>
/// Draws from the system's cryptographic source: dice must not be guessable, and the
/// source is safe to call from any thread, unlike a shared System.Random.
/// </remarks>
internal class RandomNumberGenerator : IRandomNumberGenerator
{
    /// <inheritdoc />
    public int Generate(int minValue, int maxValue) => CryptographicGenerator.GetInt32(minValue, maxValue + 1);

    /// <inheritdoc />
    public int Generate(int maxValue) => Generate(1, maxValue);
}
