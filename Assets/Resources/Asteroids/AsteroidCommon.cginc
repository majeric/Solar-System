#ifndef ASTEROID_COMMON_INCLUDED
#define ASTEROID_COMMON_INCLUDED

// Shared by the asteroid shaders. The belt's rocks are drawn from a buffer the compute shader fills (AsteroidBelt.compute),
// one indirect instanced draw per pile, each draw reading its own region from _InstanceOffset. With ASTEROID_OBJECT the
// same shader draws an ordinary renderer instead: a rock near the ship made real (AsteroidProxy), placed by its transform.

// The sun, set every frame by AsteroidBelt: each rock is lit from the sun's real direction from that rock
float4 _AsteroidSunPosition;
float4 _AsteroidSunColour;

struct AsteroidRock
{
	float4 positionRadius;
	float4 rotation;   // quaternion
	float4 stretch;    // proportions (xyz)
	float4 colour;
};

float3 AsteroidRotate(float4 q, float3 v)
{
	float3 t = 2 * cross(q.xyz, v);
	return v + q.w * t + cross(q.xyz, t);
}

// Lit by the sun alone, as everything in the game is: no ambient, no fill. The night side of a rock is black
float3 AsteroidSunLight(float3 worldPos, float3 normal)
{
	float3 toSun = normalize(_AsteroidSunPosition.xyz - worldPos);
	return _AsteroidSunColour.rgb * saturate(dot(normal, toSun));
}

#if defined(ASTEROID_OBJECT)

// The including shader declares _Tint, in its material's constant buffer

void AsteroidTransform(float3 vertex, float3 normal, uint instanceID, out float3 worldPos, out float3 worldNormal, out float3 tint)
{
	worldPos = mul(unity_ObjectToWorld, float4(vertex, 1)).xyz;
	worldNormal = normalize(mul(normal, (float3x3)unity_WorldToObject));
	tint = _Tint.rgb;
}

#else

StructuredBuffer<AsteroidRock> _Instances;
int _InstanceOffset;

AsteroidRock AsteroidInstance(uint instanceID)
{
	return _Instances[(uint)_InstanceOffset + instanceID];
}

void AsteroidTransform(float3 vertex, float3 normal, uint instanceID, out float3 worldPos, out float3 worldNormal, out float3 tint)
{
	AsteroidRock rock = AsteroidInstance(instanceID);
	float3 local = vertex * rock.stretch.xyz * rock.positionRadius.w;
	worldPos = rock.positionRadius.xyz + AsteroidRotate(rock.rotation, local);
	// Stretched, a face's normal leans the other way: scaled by the inverse of the stretch
	worldNormal = normalize(AsteroidRotate(rock.rotation, normal / rock.stretch.xyz));
	tint = rock.colour.rgb;
}

#endif

#endif
