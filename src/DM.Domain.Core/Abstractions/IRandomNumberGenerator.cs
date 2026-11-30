namespace DM.Domain.Core.Abstractions;

/// <summary>
/// Generates random integer numbers
/// </summary>
public interface IRandomNumberGenerator
{
    /// <summary>
    /// Generate random integer number in range, both ends included
    /// </summary>
    /// <param name="minValue">Minimal possible value</param>
    /// <param name="maxValue">Maximum possible value</param>
    /// <returns>Random number</returns>
    int Generate(int minValue, int maxValue);

    /// <summary>
    /// Generate random integer number from 1 to maxValue, both included
    /// </summary>
    /// <param name="maxValue">Maximum possible value</param>
    /// <returns>Random number</returns>
    int Generate(int maxValue);
}
