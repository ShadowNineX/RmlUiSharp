using System.Collections;

namespace RmlUiSharp;

/// <summary>An immutable set of native property identifiers with ascending numeric iteration.</summary>
/// <remarks>The set stores IDs from 1 to 127, including IDs for custom properties. Interpret custom
/// IDs using the session that registered them. A default value is empty.</remarks>
public readonly record struct RmlPropertyIdSet : IReadOnlyCollection<RmlPropertyId>
{
    private const int PropertyIdLimit = 128;
    private readonly UInt128 _bits;

    private RmlPropertyIdSet(UInt128 bits) => _bits = bits;

    /// <summary>Copies IDs into a set. Repeated IDs occupy one entry.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An ID is outside the native property range.</exception>
    public RmlPropertyIdSet(IEnumerable<RmlPropertyId> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        UInt128 bits = 0;
        foreach (var id in ids)
            bits |= RequireMask(id);
        _bits = bits;
    }

    /// <summary>Gets the number of distinct IDs in the set.</summary>
    public int Count => (int)UInt128.PopCount(_bits);

    /// <summary>Gets whether the set has no IDs.</summary>
    public bool IsEmpty => _bits == 0;

    /// <summary>Checks membership. An out-of-range ID is absent.</summary>
    public bool Contains(RmlPropertyId id) => IsSupported(id) && (_bits & Mask(id)) != 0;

    /// <summary>Returns a copy containing the given ID.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ID is outside the native property range.</exception>
    public RmlPropertyIdSet With(RmlPropertyId id) => new(_bits | RequireMask(id));

    /// <summary>Returns a copy excluding the given ID.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ID is outside the native property range.</exception>
    public RmlPropertyIdSet Without(RmlPropertyId id) => new(_bits & ~RequireMask(id));

    /// <summary>Returns the IDs present in either set.</summary>
    public RmlPropertyIdSet Union(RmlPropertyIdSet other) => new(_bits | other._bits);

    /// <summary>Returns the IDs present in both sets.</summary>
    public RmlPropertyIdSet Intersect(RmlPropertyIdSet other) => new(_bits & other._bits);

    /// <summary>Enumerates the IDs in ascending numeric order.</summary>
    public IEnumerator<RmlPropertyId> GetEnumerator()
    {
        var remaining = _bits;
        while (remaining != 0)
        {
            yield return (RmlPropertyId)(byte)UInt128.TrailingZeroCount(remaining);
            remaining &= remaining - 1;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static bool IsSupported(RmlPropertyId id) => (int)id is > 0 and < PropertyIdLimit;
    private static UInt128 Mask(RmlPropertyId id) => (UInt128)1 << (int)id;

    private static UInt128 RequireMask(RmlPropertyId id)
    {
        if (!IsSupported(id))
            throw new ArgumentOutOfRangeException(nameof(id), id, "Expected a native property ID from 1 through 127.");
        return Mask(id);
    }
}
