// The lamps in a railway bore, sent by Layout.BoreLamps: world place, and range in w. Plain maths, no pipeline.
#ifndef BORE_LINING_INCLUDED
#define BORE_LINING_INCLUDED

#define BORE_MOST_LAMPS 16

float4 _BoreLamps[BORE_MOST_LAMPS];
float _BoreLampCount;

// What the lamps give a surface: the steep falloff of the game's other lamps, gone by the lamp's range
float BoreLight(float3 position, float3 normal)
{
	float light = 0;
	int count = (int)_BoreLampCount;
	for (int i = 0; i < count && i < BORE_MOST_LAMPS; i++)
	{
		float3 toLamp = _BoreLamps[i].xyz - position;
		float reach = max(_BoreLamps[i].w, 0.01);
		float distanceSquared = dot(toLamp, toLamp);
		float ratio = distanceSquared / (reach * reach);
		if (ratio < 1)
		{
			float facing = saturate(dot(normal, toLamp / sqrt(max(distanceSquared, 0.0001))));
			float window = (1 - ratio) * (1 - ratio);
			light += (0.25 + 0.75 * facing) * window / (1 + 25 * ratio);
		}
	}
	return light;
}

#endif
