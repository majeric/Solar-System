// Atmosphere lighting shared by the atmosphere effect and anything lit through the atmosphere (clouds), so both use
// the same authoritative numbers: the baked optical depth table and the scattering coefficients from
// AtmosphereSettings. Heights are fractions of the atmosphere's thickness (0 = surface, 1 = top).

#ifndef ATMOSPHERE_COMMON_INCLUDED
#define ATMOSPHERE_COMMON_INCLUDED

// Optical depth along a ray from a point to the edge of the atmosphere (planet radius = 1), baked by
// AtmosphereTexture.compute; x = angle between the ray and local up, y = height
sampler2D _BakedOpticalDepth;
float4 scatteringCoefficients;

float BakedOpticalDepth(float height01, float cosAngleToUp)
{
	float uvX = 1 - (cosAngleToUp * .5 + .5);
	return tex2Dlod(_BakedOpticalDepth, float4(uvX, saturate(height01), 0, 0)).r;
}

// Fraction of light (per colour) that survives the given optical depth
float3 AtmosphereTransmittance(float opticalDepth)
{
	return exp(-opticalDepth * scatteringCoefficients.rgb);
}

// Fraction of sunlight (per colour) reaching a point after crossing the atmosphere towards the sun
float3 SunTransmittance(float height01, float cosSunToUp)
{
	return AtmosphereTransmittance(BakedOpticalDepth(height01, cosSunToUp));
}

#endif
