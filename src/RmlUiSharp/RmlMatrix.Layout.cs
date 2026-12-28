using System.Numerics;

namespace RmlUiSharp;

public static partial class RmlMatrix
{
    /// <summary>Creates a renderer-compatible matrix from four mathematical rows in RmlUi order.</summary>
    /// <remarks>The returned managed matrix stores these vectors as columns.</remarks>
    public static Matrix4x4 FromRows(Vector4 first, Vector4 second, Vector4 third, Vector4 fourth) =>
        Matrix4x4.Transpose(FromColumns(first, second, third, fourth));

    /// <summary>Creates a renderer-compatible matrix from four mathematical columns in RmlUi order.</summary>
    /// <remarks>The returned managed matrix stores these vectors as rows.</remarks>
    public static Matrix4x4 FromColumns(Vector4 first, Vector4 second, Vector4 third, Vector4 fourth) =>
        new(first.X, first.Y, first.Z, first.W,
            second.X, second.Y, second.Z, second.W,
            third.X, third.Y, third.Z, third.W,
            fourth.X, fourth.Y, fourth.Z, fourth.W);

    /// <summary>Reads the first 16 components as the mathematical rows of an RmlUi matrix.</summary>
    /// <param name="components">At least 16 values, ordered by row and then column.</param>
    /// <returns>A matrix ready for managed rendering or transformation.</returns>
    /// <exception cref="ArgumentException"><paramref name="components"/> has fewer than 16 values.</exception>
    public static Matrix4x4 FromRowMajor(ReadOnlySpan<float> components) =>
        Matrix4x4.Transpose(FromColumnMajor(components));

    /// <summary>Reads the first 16 components as the mathematical columns of an RmlUi matrix.</summary>
    /// <param name="components">At least 16 values, ordered by column and then row.</param>
    /// <returns>A matrix ready for managed rendering or transformation.</returns>
    /// <exception cref="ArgumentException"><paramref name="components"/> has fewer than 16 values.</exception>
    public static Matrix4x4 FromColumnMajor(ReadOnlySpan<float> components)
    {
        if (components.Length < 16) throw new ArgumentException("Expected at least 16 matrix components.", nameof(components));
        return FromColumns(new(components), new(components[4..]), new(components[8..]), new(components[12..]));
    }

    /// <summary>Writes the mathematical rows of the RmlUi matrix to the first 16 values of a span.</summary>
    /// <param name="matrix">A matrix in the managed renderer layout.</param>
    /// <param name="destination">At least 16 entries to receive the values in row order.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has fewer than 16 entries.</exception>
    public static void CopyToRowMajor(Matrix4x4 matrix, Span<float> destination) =>
        CopyToColumnMajor(Matrix4x4.Transpose(matrix), destination);

    /// <summary>Writes the mathematical columns of the RmlUi matrix to the first 16 values of a span.</summary>
    /// <param name="matrix">A matrix in the managed renderer layout.</param>
    /// <param name="destination">At least 16 entries to receive the values in column order.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has fewer than 16 entries.</exception>
    public static void CopyToColumnMajor(Matrix4x4 matrix, Span<float> destination)
    {
        if (destination.Length < 16) throw new ArgumentException("Expected room for 16 matrix components.", nameof(destination));
        matrix[0].CopyTo(destination);
        matrix[1].CopyTo(destination[4..]);
        matrix[2].CopyTo(destination[8..]);
        matrix[3].CopyTo(destination[12..]);
    }
}
