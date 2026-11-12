namespace Astronomy.Astro;

/// <summary>Enkel 3D-vektor för koordinatberäkningar.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public Vec3 Normalized() { var l = Length; return l > 0 ? new Vec3(X / l, Y / l, Z / l) : this; }
    public double Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;
    public Vec3 Cross(Vec3 o) => new(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public static Vec3 operator *(double k, Vec3 a) => new(a.X * k, a.Y * k, a.Z * k);

    /// <summary>Enhetsvektor från sfäriska koordinater (grader): longitud/rektascension och latitud/deklination.</summary>
    public static Vec3 FromSpherical(double lonDeg, double latDeg)
    {
        double lo = lonDeg * AstroMath.Deg, la = latDeg * AstroMath.Deg;
        double c = Math.Cos(la);
        return new Vec3(c * Math.Cos(lo), c * Math.Sin(lo), Math.Sin(la));
    }

    /// <summary>Longitud (0–360°) och latitud (−90–90°) för vektorn.</summary>
    public (double LonDeg, double LatDeg) ToSpherical()
    {
        double r = Length;
        if (r == 0) return (0, 0);
        double lon = Math.Atan2(Y, X) * AstroMath.Rad;
        double lat = Math.Asin(Math.Clamp(Z / r, -1, 1)) * AstroMath.Rad;
        return (AstroMath.Norm360(lon), lat);
    }
}

/// <summary>3×3-matris (rotationer mellan koordinatsystem).</summary>
public readonly struct Mat3
{
    public readonly double M11, M12, M13, M21, M22, M23, M31, M32, M33;

    public Mat3(double m11, double m12, double m13, double m21, double m22, double m23, double m31, double m32, double m33)
    {
        M11 = m11; M12 = m12; M13 = m13; M21 = m21; M22 = m22; M23 = m23; M31 = m31; M32 = m32; M33 = m33;
    }

    public static Mat3 Identity => new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    public Vec3 Apply(Vec3 v) => new(
        M11 * v.X + M12 * v.Y + M13 * v.Z,
        M21 * v.X + M22 * v.Y + M23 * v.Z,
        M31 * v.X + M32 * v.Y + M33 * v.Z);

    public Mat3 Transposed => new(M11, M21, M31, M12, M22, M32, M13, M23, M33);

    /// <summary>a * b: först b, sedan a.</summary>
    public static Mat3 operator *(Mat3 a, Mat3 b) => new(
        a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31, a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32, a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,
        a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31, a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32, a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,
        a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31, a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32, a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33);

    /// <summary>Rotation kring z-axeln med vinkeln a (radianer), moturs sett från +z.</summary>
    public static Mat3 RotZ(double a)
    {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new(c, -s, 0, s, c, 0, 0, 0, 1);
    }

    /// <summary>Rotation kring x-axeln med vinkeln a (radianer).</summary>
    public static Mat3 RotX(double a)
    {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new(1, 0, 0, 0, c, -s, 0, s, c);
    }
}
