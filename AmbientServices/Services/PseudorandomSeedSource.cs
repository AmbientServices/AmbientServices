namespace AmbientServices;

/// <summary>
/// An interface that abstracts a source of seeds for <see cref="Pseudorandom.Next"/> and seed-generating <see cref="Pseudorandom"/> construction, which can be overridden to make code that seeds itself reproducible in tests.
/// </summary>
/// <remarks>
/// Note that there is no default implementation for this interface.  This results in a default of null, which falls back to the built-in global seed stream.
/// <pitch>
/// Code that takes its randomness from <see cref="Pseudorandom.Next"/> gets a new, unrepeatable seed on every run, so a test cannot replay what it saw.  Set a seed source, globally or for one call context, and every <see cref="Pseudorandom.Next"/> (and every <c>new Pseudorandom(true)</c>) under it takes its seed from that source instead, without the code under test passing a seed around.
/// </pitch>
/// <pledge>
/// <see cref="NextSeed"/> is called once for each seed-generated <see cref="Pseudorandom"/>, on the thread creating it, and its value is that instance's seed, unchanged.  It may be called from many threads at once, so a realization shared across threads must be thread-safe.  Seeds it repeats give repeated streams; distinctness is the realization's to provide when it is wanted.  With no source set, seeds come from the built-in stream described by <see cref="Pseudorandom"/>'s Plan.
/// </pledge>
/// </remarks>
public interface IAmbientPseudorandomSeedSource
{
    /// <summary>
    /// Gets the seed for the next seed-generated <see cref="Pseudorandom"/>.
    /// </summary>
    /// <returns>The seed, whose 64 bits are used as they are.</returns>
    long NextSeed();
}
