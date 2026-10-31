// A surface that fades out with a dither as the camera comes close, so it never hides what the player is looking at.
// The dither discards pixels in the forward pass and in the depth pass (so the depth texture agrees with what is drawn);
// shadows are cast whole.
// https://ocias.com/blog/unity-stipple-transparency-shader/
Shader "Custom/Stipple Transparency" {
Properties {
    _MainTex ("Base (RGB)", 2D) = "white" {}
    _Color ("Color", Color) = (1,1,1,1)
    _FadeDistance ("Fade Distance", Float) = 1.0
}
SubShader {
    Cull Off
    Tags { "Queue" = "Geometry" "IgnoreProjector" = "True" "RenderType" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
    LOD 200

    HLSLINCLUDE
    #pragma target 4.5
    #pragma multi_compile_instancing
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        float4 _Color;
        float _FadeDistance;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    // Discards the pixel where a 4x4 ordered dither says the surface is faded out
    void StippleClip(float4 pixelCS, float3 positionWS)
    {
        float l = length(mul(unity_CameraInvProjection, float4(1, 1, 0, 1)).xyz) * _ProjectionParams.y;
        float dst = length(positionWS - _WorldSpaceCameraPos);
        float fade = saturate((dst - l) / _FadeDistance);

        // Threshold values for each 4x4 block of pixels
        const float4x4 thresholdMatrix =
        {
            1, 9, 3, 11,
            13, 5, 15, 7,
            4, 12, 2, 10,
            16, 8, 14, 6
        };
        uint2 pixel = uint2(pixelCS.xy) % 4;
        float threshold = thresholdMatrix[pixel.x][pixel.y] / 17;

        // clip discards the pixel if the value is less than 0
        clip(fade - threshold);
    }
    ENDHLSL

    Pass
    {
        Name "ForwardLit"
        Tags { "LightMode" = "UniversalForward" }

        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
        #include "Assets/Rendering/URP/UrpLit.hlsl"

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            StippleClip(i.positionCS, i.positionWS);
            return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), _Color.rgb, 0, 0, 0, 1, true);
        }
        ENDHLSL
    }

    Pass
    {
        Name "ShadowCaster"
        Tags { "LightMode" = "ShadowCaster" }
        ZWrite On
        ZTest LEqual
        ColorMask 0

        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
        #include "Assets/Rendering/URP/UrpShadow.hlsl"

        float4 vert(Attributes v) : SV_POSITION
        {
            UNITY_SETUP_INSTANCE_ID(v);
            return ShadowClipPosition(v.positionOS.xyz, v.normalOS);
        }

        half4 frag() : SV_Target
        {
            return 0;
        }
        ENDHLSL
    }

    Pass
    {
        Name "DepthOnly"
        Tags { "LightMode" = "DepthOnly" }
        ZWrite On
        ColorMask R

        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            return o;
        }

        half frag(Varyings i) : SV_Target
        {
            StippleClip(i.positionCS, i.positionWS);
            return i.positionCS.z;
        }
        ENDHLSL
    }
}
FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
