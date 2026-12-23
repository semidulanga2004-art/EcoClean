#ifndef ECOCLEAN_STYLIZED_SHORE
#define ECOCLEAN_STYLIZED_SHORE

// Shared by the sea and the sand, so waves on the water and the wash on the beach stay in step.
// The coast runs along Z. The sea surface meets the sand at x = ShoreX.
static const float ShoreX = 11.0;

float2 Hash2(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, f.x), lerp(Hash2(i + float2(0, 1)).x, Hash2(i + float2(1, 1)).x, f.x), f.y);
}

// Drifting Voronoi: x distance to the nearest edge, y a random value per cell.
float2 Cells(float2 p, float t)
{
    float2 cell = floor(p), f = frac(p);
    float near = 8, second = 8, id = 0;
    for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            float2 g = float2(i, j), h = Hash2(cell + g);
            float2 r = g + 0.5 + 0.42 * sin(t + 6.2831 * h) - f;
            float d = dot(r, r);
            if (d < near) { second = near; near = d; id = h.x; }
            else if (d < second) second = d;
        }
    return float2(sqrt(second) - sqrt(near), id);
}

float WavePhase(float2 xz, float t) { return xz.x * 0.62 + t * 1.05 + 1.9 * Noise(xz * float2(0.02, 0.045)) + 0.6 * sin(xz.y * 0.043); }

// How far up the sand the last wave has washed, as an x position.
float WashEdge(float z, float t)
{
    float s = sin(WavePhase(float2(ShoreX, z), t) + 0.9);
    return 10.55 - 1.75 * saturate(s * 0.62 + 0.42) - 0.45 * (Noise(float2(z * 0.55, t * 0.15)) - 0.5);
}
#endif
