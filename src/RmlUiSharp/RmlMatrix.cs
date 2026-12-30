using System.Numerics;

namespace RmlUiSharp;

/// <summary>Constructs single-precision matrices with RmlUi 6.3 transform and projection conventions.</summary>
/// <remarks>The returned matrices use the <see cref="Matrix4x4"/> row-vector convention and can be sent directly to
/// the managed renderer and custom drawing APIs. Their rows are the mathematical columns of the corresponding RmlUi matrices.
/// In a product <c>first * second</c>, a point moves through <c>first</c> and then <c>second</c>.
/// Trigonometric angles are in radians.</remarks>
public static partial class RmlMatrix
{
    /// <summary>Divides each of the 16 matrix coefficients by the given scalar.</summary>
    /// <param name="matrix">The matrix whose coefficients are divided.</param>
    /// <param name="divisor">The scalar divisor, including zero and non-finite values under IEEE 754 rules.</param>
    public static Matrix4x4 Divide(Matrix4x4 matrix, float divisor) => new(
        matrix.M11 / divisor, matrix.M12 / divisor, matrix.M13 / divisor, matrix.M14 / divisor,
        matrix.M21 / divisor, matrix.M22 / divisor, matrix.M23 / divisor, matrix.M24 / divisor,
        matrix.M31 / divisor, matrix.M32 / divisor, matrix.M33 / divisor, matrix.M34 / divisor,
        matrix.M41 / divisor, matrix.M42 / divisor, matrix.M43 / divisor, matrix.M44 / divisor);

    /// <summary>Creates a diagonal matrix with one independent factor on each homogeneous axis.</summary>
    /// <param name="x">Diagonal x component.</param>
    /// <param name="y">Diagonal y component.</param>
    /// <param name="z">Diagonal z component.</param>
    /// <param name="w">Diagonal homogeneous component.</param>
    public static Matrix4x4 CreateDiagonal(float x, float y, float z, float w = 1) =>
        new(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, w);

    /// <summary>Creates the RmlUi orthographic projection with near and far depth mapped to −1 and 1.</summary>
    /// <param name="left">Left clipping coordinate.</param>
    /// <param name="right">Right clipping coordinate.</param>
    /// <param name="bottom">Bottom clipping coordinate.</param>
    /// <param name="top">Top clipping coordinate.</param>
    /// <param name="near">Near clipping coordinate on the positive z axis.</param>
    /// <param name="far">Far clipping coordinate on the positive z axis.</param>
    /// <remarks>Coincident planes follow IEEE 754 division by zero.</remarks>
    public static Matrix4x4 CreateOrthographicOffCenter(float left, float right, float bottom, float top, float near, float far)
    {
        float width = right - left;
        float height = top - bottom;
        float depth = far - near;
        return new(2 / width, 0, 0, 0, 0, 2 / height, 0, 0, 0, 0, 2 / depth, 0,
            -(right + left) / width, -(top + bottom) / height, -(far + near) / depth, 1);
    }

    /// <summary>Creates the RmlUi perspective frustum with near and far depth mapped to −1 and 1 after the divide.</summary>
    /// <param name="left">Left coordinate on the near plane.</param>
    /// <param name="right">Right coordinate on the near plane.</param>
    /// <param name="bottom">Bottom coordinate on the near plane.</param>
    /// <param name="top">Top coordinate on the near plane.</param>
    /// <param name="near">Positive distance from the origin to the near plane at z = −near.</param>
    /// <param name="far">Positive distance from the origin to the far plane at z = −far.</param>
    /// <remarks>Coincident planes follow IEEE 754 division by zero.</remarks>
    public static Matrix4x4 CreatePerspectiveOffCenter(float left, float right, float bottom, float top, float near, float far)
    {
        float width = right - left;
        float height = top - bottom;
        float depth = far - near;
        return new(2 * near / width, 0, 0, 0, 0, 2 * near / height, 0, 0,
            (right + left) / width, (top + bottom) / height, -(far + near) / depth, -1,
            0, 0, -(2 * far * near) / depth, 0);
    }

    /// <summary>Creates the CSS perspective transform whose homogeneous coordinate is reduced by z divided by distance.</summary>
    /// <param name="distance">Perspective distance in the same units as z.</param>
    /// <remarks>A zero distance produces an infinite perspective coefficient.</remarks>
    public static Matrix4x4 CreatePerspective(float distance) => Matrix4x4.Identity with { M34 = -1 / distance };

    /// <summary>Creates a translation along all three axes.</summary>
    /// <param name="offset">The translation vector.</param>
    public static Matrix4x4 CreateTranslation(Vector3 offset) => Matrix4x4.CreateTranslation(offset);

    /// <summary>Creates a translation along all three axes.</summary>
    /// <param name="x">Translation along x.</param>
    /// <param name="y">Translation along y.</param>
    /// <param name="z">Translation along z.</param>
    public static Matrix4x4 CreateTranslation(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);

    /// <summary>Creates a translation of the specified distance along x.</summary>
    public static Matrix4x4 CreateTranslationX(float distance) => CreateTranslation(distance, 0, 0);

    /// <summary>Creates a translation of the specified distance along y.</summary>
    public static Matrix4x4 CreateTranslationY(float distance) => CreateTranslation(0, distance, 0);

    /// <summary>Creates a translation of the specified distance along z.</summary>
    public static Matrix4x4 CreateTranslationZ(float distance) => CreateTranslation(0, 0, distance);

    /// <summary>Creates a scale about the origin with an independent factor for each axis.</summary>
    /// <param name="x">Horizontal scale.</param>
    /// <param name="y">Vertical scale.</param>
    /// <param name="z">Depth scale.</param>
    public static Matrix4x4 CreateScale(float x, float y, float z) => Matrix4x4.CreateScale(x, y, z);

    /// <summary>Creates a scale that applies only to x coordinates.</summary>
    public static Matrix4x4 CreateScaleX(float scale) => CreateScale(scale, 1, 1);

    /// <summary>Creates a scale that applies only to y coordinates.</summary>
    public static Matrix4x4 CreateScaleY(float scale) => CreateScale(1, scale, 1);

    /// <summary>Creates a scale that applies only to z coordinates.</summary>
    public static Matrix4x4 CreateScaleZ(float scale) => CreateScale(1, 1, scale);

    /// <summary>Creates a rotation about the supplied axis through the origin.</summary>
    /// <param name="axis">The rotation axis. RmlUi normalizes axes with a length of at least 0.0001.</param>
    /// <param name="radians">The angle in radians.</param>
    /// <remarks>A near-zero axis retains its components, preserving RmlUi's behavior for degenerate axes.</remarks>
    public static Matrix4x4 CreateFromAxisAngle(Vector3 axis, float radians)
    {
        Vector3 normal = RmlMath.Normalize(axis);
        float x = normal.X, y = normal.Y, z = normal.Z;
        float sin = RmlMath.Sin(radians), cos = RmlMath.Cos(radians);
        float oneMinusCos = 1 - cos;
        return new(
            x * x * oneMinusCos + cos, y * x * oneMinusCos + z * sin, z * x * oneMinusCos - y * sin, 0,
            x * y * oneMinusCos - z * sin, y * y * oneMinusCos + cos, z * y * oneMinusCos + x * sin, 0,
            x * z * oneMinusCos + y * sin, y * z * oneMinusCos - x * sin, z * z * oneMinusCos + cos, 0,
            0, 0, 0, 1);
    }

    /// <summary>Creates a rotation about the x axis through the origin, with the angle in radians.</summary>
    public static Matrix4x4 CreateRotationX(float radians) => Matrix4x4.CreateRotationX(radians);

    /// <summary>Creates a rotation about the y axis through the origin, with the angle in radians.</summary>
    public static Matrix4x4 CreateRotationY(float radians) => Matrix4x4.CreateRotationY(radians);

    /// <summary>Creates a rotation about the z axis through the origin, with the angle in radians.</summary>
    public static Matrix4x4 CreateRotationZ(float radians) => Matrix4x4.CreateRotationZ(radians);

    /// <summary>Creates simultaneous two-dimensional shears from the original x and y coordinates.</summary>
    /// <param name="xRadians">The angle determining the contribution of y to x.</param>
    /// <param name="yRadians">The angle determining the contribution of x to y.</param>
    public static Matrix4x4 CreateSkew(float xRadians, float yRadians) =>
        Matrix4x4.Identity with { M21 = RmlMath.Tan(xRadians), M12 = RmlMath.Tan(yRadians) };

    /// <summary>Creates a shear along x using the given angle in radians.</summary>
    public static Matrix4x4 CreateSkewX(float radians) => CreateSkew(radians, 0);

    /// <summary>Creates a shear along y using the given angle in radians.</summary>
    public static Matrix4x4 CreateSkewY(float radians) => CreateSkew(0, radians);

    /// <summary>Composes RmlUi's decomposed matrix components into a transform.</summary>
    /// <param name="translation">The displacement applied after rotation.</param>
    /// <param name="scale">The initial scale of the three spatial coordinates.</param>
    /// <param name="skew">The raw xy, xz and yz shear factors. These values are coefficients rather than angles.</param>
    /// <param name="perspective">The homogeneous projection factors. Use (0, 0, 0, 1) to keep the usual homogeneous coordinate.</param>
    /// <param name="rotation">The quaternion applied after skew. RmlUi uses its components without renormalizing them.</param>
    /// <returns>A matrix applying scale, skew, rotation, translation and perspective in that order.</returns>
    /// <remarks>RmlUi 6.3 reuses its temporary shear matrix. When xy and yz are nonzero and xz is zero,
    /// the xy step applies the yz shear a second time.</remarks>
    public static Matrix4x4 Compose(Vector3 translation, Vector3 scale, Vector3 skew, Vector4 perspective, Quaternion rotation)
    {
        var matrix = Matrix4x4.Identity with
        {
            M14 = perspective.X, M24 = perspective.Y, M34 = perspective.Z, M44 = perspective.W
        };

        // The native translation adds each column to column four in turn. Those columns are managed rows.
        for (int i = 0; i < 3; i++)
            matrix[3] += translation[i] * matrix[i];

        float x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        var rotationMatrix = new Matrix4x4(
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
            0, 0, 0, 1);

        // Transposition turns each native right multiplication into a managed left multiplication.
        matrix = MultiplyInComponentOrder(rotationMatrix, matrix);
        var shear = Matrix4x4.Identity;
        if (skew.Z != 0)
        {
            shear.M32 = skew.Z;
            matrix = MultiplyInComponentOrder(shear, matrix);
        }
        if (skew.Y != 0)
        {
            shear.M32 = 0;
            shear.M31 = skew.Y;
            matrix = MultiplyInComponentOrder(shear, matrix);
        }
        if (skew.X != 0)
        {
            shear.M31 = 0;
            shear.M21 = skew.X;
            matrix = MultiplyInComponentOrder(shear, matrix);
        }

        for (int i = 0; i < 3; i++)
            matrix[i] *= scale[i];
        return matrix;
    }

    /// <summary>Composes a decomposed transform snapshot using RmlUi's component order.</summary>
    public static Matrix4x4 Compose(RmlDecomposedTransform transform) =>
        Compose(transform.Translation, transform.Scale, transform.Skew, transform.Perspective, transform.Rotation);

    private static Matrix4x4 MultiplyInComponentOrder(Matrix4x4 left, Matrix4x4 right)
    {
        Matrix4x4 result = default;
        for (int i = 0; i < 4; i++)
        {
            Vector4 row = left[i];
            result[i] = row.X * right[0] + row.Y * right[1] + row.Z * right[2] + row.W * right[3];
        }
        return result;
    }
}
