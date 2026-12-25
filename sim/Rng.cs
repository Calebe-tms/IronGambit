namespace IronGambit.Sim;

/// <summary>Gerador próprio (SplitMix64): a sequência não depende da versão do .NET.</summary>
public sealed class Rng(ulong seed)
{
    private ulong _state = seed;

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public int NextInt(int maxExclusive) => (int)(NextULong() % (ulong)maxExclusive);
    public float Range(float min, float max) => min + (max - min) * ((NextULong() >> 40) / 16777216f);
}
