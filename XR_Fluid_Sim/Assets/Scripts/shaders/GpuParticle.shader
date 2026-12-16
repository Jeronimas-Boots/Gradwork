Shader "XRFluid/GpuParticle"
{
    Properties
    {
        _ParticleDiameter ("Particle Diameter", Float) = 0.01
        _ParticleColor ("Particle Color", Color) = (0, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            ZWrite On
            Cull Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct ParticleCore
            {
                float3 position;
                float density;
                float3 velocity;
                uint cell;
            };

            StructuredBuffer<ParticleCore> _Particles;
            uint _ParticleCount;

            CBUFFER_START(UnityPerMaterial)
                float _ParticleDiameter;
                float4 _ParticleColor;
            CBUFFER_END

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            
            #if UNITY_ANY_INSTANCING_ENABLED
                UNITY_VERTEX_INPUT_INSTANCE_ID
            #else
                uint instanceID : SV_InstanceID;
            #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 quadUV : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            static const float2 kCorners[6] =
            {
                float2(-1, -1), float2(-1,  1), float2( 1,  1),
                float2(-1, -1), float2( 1,  1), float2( 1, -1)
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);

                #if UNITY_ANY_INSTANCING_ENABLED
                    uint particleIndex = unity_InstanceID;
                #else
                    uint particleIndex = input.instanceID;
                #endif

                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 centerWS = _Particles[particleIndex].position;
                float2 corner = kCorners[input.vertexID % 6];

                float3 camRight = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(1, 0, 0)));
                float3 camUp = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(0, 1, 0)));
                
                float halfSize = _ParticleDiameter * 0.5;
                float3 positionWS = centerWS + (camRight * corner.x + camUp * corner.y) * halfSize;
                
                output.positionCS = TransformWorldToHClip(positionWS);
                output.quadUV = corner * 0.5 + 0.5;

                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);


                // [0,1] -> [-1,1], centered on the billboard
                float2 p  = input.quadUV * 2.0 - 1.0;
                float  r2 = dot(p, p);

                clip(1.0 - r2);

                float  z = sqrt(saturate(1.0 - r2));
                float3 n = float3(p, z);

                float3 L       = normalize(float3(0.4, 0.6, 0.7));
                float  diffuse = saturate(dot(n, L) * 0.5 + 0.5);   // wrap lighting, keeps the dark side readable
                float  spec    = pow(saturate(dot(n, normalize(L + float3(0, 0, 1)))), 32.0) * 0.25;

                half3 color = _ParticleColor.rgb * diffuse + spec;
                return half4(color, _ParticleColor.a);
            }

            ENDHLSL
        }
    }
}