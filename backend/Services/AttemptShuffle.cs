using System.Security.Cryptography;

namespace ExamSphere.Api.Services;

/// <summary>
/// Pure per-student ordering, with no database access so it is easy to unit test. Each attempt stores one
/// random seed, and the question order and every question's option order are derived from it: a resume shows
/// the same paper, and students sitting side by side get different ones. Items are only reordered, never
/// changed, so saved answers, scoring and results keep working with question and option ids.
/// </summary>
public static class AttemptShuffle
{
    // SplitMix64 (Steele, Lea and Flood, 2014): a tiny, well-mixed generator whose sequence is fixed by its
    // definition. System.Random is not used because its seeded sequence may change between .NET versions,
    // which would reorder the papers of students who are in the middle of an exam during an upgrade.
    private const ulong Gamma = 0x9E3779B97F4A7C15;

    /// <summary>A new random seed for an attempt.</summary>
    public static long NewSeed() => BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long)));

    /// <summary>The exam's questions in this attempt's order.</summary>
    public static List<T> Questions<T>(IReadOnlyList<T> questions, long seed) =>
        Shuffle(questions, unchecked((ulong)seed));

    /// <summary>
    /// One question's options in this attempt's order. Each question gets its own stream from the seed and its
    /// id, so its option order does not depend on the other questions of the exam.
    /// </summary>
    public static List<T> Options<T>(IReadOnlyList<T> options, long seed, int questionId) =>
        Shuffle(options, unchecked((ulong)seed) ^ Mix(unchecked((ulong)questionId)));

    /// <summary>Fisher-Yates shuffle of a copy; the given list is not changed.</summary>
    private static List<T> Shuffle<T>(IReadOnlyList<T> items, ulong state)
    {
        var shuffled = items.ToList();
        for (var i = shuffled.Count - 1; i > 0; i--)
        {
            // The modulo bias is below 2^-50 for any list an exam can have, far too small to matter.
            var j = (int)(Next(ref state) % (ulong)(i + 1));
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }
        return shuffled;
    }

    private static ulong Next(ref ulong state)
    {
        state = unchecked(state + Gamma);
        return Mix(state);
    }

    private static ulong Mix(ulong value)
    {
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EB);
        return value ^ (value >> 31);
    }
}
