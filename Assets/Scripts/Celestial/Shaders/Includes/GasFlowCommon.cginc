// Cube map stored as a 6-slice texture array (so compute shaders can write every face), shared by the gas giant
// flow bake (GasFlowBake.compute), the gas envelope and the clouds.

#ifndef GAS_FLOW_COMMON_INCLUDED
#define GAS_FLOW_COMMON_INCLUDED

// uv in [0, 1] on the given face -> unit direction
float3 FaceUVToDirection(uint face, float2 uv)
{
    float2 st = uv * 2 - 1;
    float3 d;
    if (face == 0) d = float3(1, st.y, -st.x);
    else if (face == 1) d = float3(-1, st.y, st.x);
    else if (face == 2) d = float3(st.x, 1, -st.y);
    else if (face == 3) d = float3(st.x, -1, st.y);
    else if (face == 4) d = float3(st.x, st.y, 1);
    else d = float3(-st.x, st.y, -1);
    return normalize(d);
}

// Unit direction -> (u, v, face) for sampling the texture array
float3 DirectionToFaceUV(float3 d)
{
    float3 a = abs(d);
    float2 st;
    float face;
    if (a.x >= a.y && a.x >= a.z)
    {
        face = d.x > 0 ? 0 : 1;
        st = d.x > 0 ? float2(-d.z, d.y) : float2(d.z, d.y);
        st /= a.x;
    }
    else if (a.y >= a.z)
    {
        face = d.y > 0 ? 2 : 3;
        st = d.y > 0 ? float2(d.x, -d.z) : float2(d.x, d.z);
        st /= a.y;
    }
    else
    {
        face = d.z > 0 ? 4 : 5;
        st = d.z > 0 ? float2(d.x, d.y) : float2(-d.x, d.y);
        st /= a.z;
    }

    return float3(st * 0.5 + 0.5, face);
}

// Rotation of the whole flow pattern with the planet's cloud deck (same convention in every shader that samples it)
float3 FlowRotate(float3 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
}

#endif
