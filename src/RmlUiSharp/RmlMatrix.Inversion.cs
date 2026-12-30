using System.Numerics;

namespace RmlUiSharp;

public static partial class RmlMatrix
{
    /// <summary>Computes a determinant using the single-precision cofactor order of RmlUi 6.3.</summary>
    /// <param name="matrix">A matrix in the managed renderer layout.</param>
    public static float GetDeterminant(Matrix4x4 matrix) =>
        ExpandFirstRow(matrix[0], CofactorRow(matrix[1], matrix[2], matrix[3], negative: false));

    /// <summary>Tries to invert a matrix using the single-precision cofactor order of RmlUi 6.3.</summary>
    /// <param name="matrix">A matrix in the managed renderer layout.</param>
    /// <param name="inverse">The inverse on success, or the input matrix on failure.</param>
    /// <returns>False if the computed determinant compares equal to zero.</returns>
    /// <remarks>Nonfinite components propagate through the arithmetic as in RmlUi.</remarks>
    public static bool TryInvert(Matrix4x4 matrix, out Matrix4x4 inverse)
    {
        Vector4 first = matrix[0], second = matrix[1], third = matrix[2], fourth = matrix[3];
        var firstCofactors = CofactorRow(second, third, fourth, negative: false);
        float determinant = ExpandFirstRow(first, firstCofactors);
        if (determinant == 0f)
        {
            inverse = matrix;
            return false;
        }

        // The adjugate stores the managed cofactor rows as columns.
        var adjugate = FromRows(firstCofactors,
            CofactorRow(first, third, fourth, negative: true),
            CofactorRow(first, second, fourth, negative: false),
            CofactorRow(first, second, third, negative: true));
        inverse = adjugate * (1f / determinant);
        return true;
    }

    private static float ExpandFirstRow(Vector4 row, Vector4 cofactors) =>
        row.X * cofactors.X + row.Y * cofactors.Y + row.Z * cofactors.Z + row.W * cofactors.W;

    private static Vector4 CofactorRow(Vector4 first, Vector4 second, Vector4 third, bool negative) =>
        new(Minor(first, second, third, 1, 2, 3, negative),
            Minor(first, second, third, 0, 2, 3, !negative),
            Minor(first, second, third, 0, 1, 3, negative),
            Minor(first, second, third, 0, 1, 2, !negative));

    private static float Minor(Vector4 first, Vector4 second, Vector4 third, int x, int y, int z, bool negative)
    {
        // Preserve the pinned order of each three-factor product, including its initial sign.
        float a = negative ? -first[x] : first[x];
        float b = negative ? -second[x] : second[x];
        float c = negative ? -third[x] : third[x];
        return a * second[y] * third[z] - a * second[z] * third[y]
            - b * first[y] * third[z] + b * first[z] * third[y]
            + c * first[y] * second[z] - c * first[z] * second[y];
    }
}
