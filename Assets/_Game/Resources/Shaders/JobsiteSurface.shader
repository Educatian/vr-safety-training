// Lit surface for objects that only had a flat colour. Projects a packed detail map from three sides using the object's own
// scaled space, so it needs no UVs, never stretches on scaled boxes and does not swim on moving machines. Statically
// batched meshes are already in world space, which this formula also handles (their matrix is identity).
Shader "Jobsite/Surface"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (.5,.5,.5,1)
        _Detail("Detail (variation, roughness, normal xy)", 2D) = "grey" {}
        _Metres("Metres per tile", Float) = 1.6
        _Variation("Brightness variation", Range(0,2)) = 1
        _Bump("Relief", Range(0,2)) = 1
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = .5
        _WearColor("Wear colour", Color) = (.23,.12,.07,1)
        _Wear("Wear", Range(0,1)) = 0
        _Grime("Ground splash", Range(0,1)) = .35
        _Upright("Grain runs upright", Float) = 0
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _WearColor, _EmissionColor;
            float4 _Detail_ST;
            float _Metres;
            half _Variation, _Bump, _Metallic, _Smoothness, _Wear, _Grime, _Upright;
        CBUFFER_END
        float3 ObjectScale()
        {
            return float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 nws : TEXCOORD1; float3 q : TEXCOORD2; float3 nq : TEXCOORD3;
                half4 fogLight : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };

            V Vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 s = max(ObjectScale(), 1e-4);
                o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.nws = TransformObjectToWorldNormal(i.n);
                o.q = i.p.xyz * s; o.nq = i.n / s;
                o.fogLight = half4(VertexLighting(o.ws, o.nws), ComputeFogFactor(o.cs.z));
                return o;
            }

            half4 Tap(float2 uv) { return SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uv); }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 nq = normalize(i.nq); half3 w = pow(abs((half3)nq), 6); w /= w.x + w.y + w.z;
                float3 q = i.q / max(_Metres, .01);
                float2 ux = lerp(q.zy, q.yz, _Upright), uy = q.xz, uz = lerp(q.xy, q.yx, _Upright);
                half4 dx = Tap(ux), dy = Tap(uy), dz = Tap(uz);
                half4 d = dx * w.x + dy * w.y + dz * w.z;
                half far = Tap(q.xz * .13 + q.y * .11).r - .5;                      // large, slow variation hides the repeat
                half2 bx = (dx.ba * 2 - 1) * _Bump, by = (dy.ba * 2 - 1) * _Bump, bz = (dz.ba * 2 - 1) * _Bump;
                bx = lerp(bx, bx.yx, _Upright); bz = lerp(bz, bz.yx, _Upright);
                float3 n = normalize(nq + float3(0, bx.y, bx.x) * w.x + float3(by.x, 0, by.y) * w.y + float3(bz.x, bz.y, 0) * w.z);
                float3 s = max(ObjectScale(), 1e-4);
                float3 nws = normalize(mul((float3x3)UNITY_MATRIX_M, n / s));

                half tone = 1 + ((d.r - .5) * 2 + far * .9) * _Variation;
                half worn = saturate((.47 - d.r - far * .5) * 7) * _Wear;
                half3 albedo = lerp(_BaseColor.rgb * tone, _WearColor.rgb * (tone * .5 + .5), worn);
                half splash = saturate(1 - i.ws.y * 1.7 + (d.r - .5) * 2 + far) * step(-.4, i.ws.y) * _Grime;
                albedo = lerp(albedo, half3(.29, .16, .10) * tone, splash * .55);
                half rough = lerp(1 - _Smoothness, saturate((1 - _Smoothness) * (.45 + d.g * 1.1)), .85);
                rough = lerp(rough, .92, max(splash, worn) * .8);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = saturate(albedo); sd.metallic = _Metallic * (1 - worn) * (1 - splash * .7); sd.smoothness = saturate(1 - rough); sd.occlusion = saturate(.8 + d.r * .4); sd.alpha = 1;
                sd.normalTS = half3(0, 0, 1); sd.emission = _EmissionColor.rgb;
                InputData id = (InputData)0;
                id.positionWS = i.ws; id.positionCS = i.cs; id.normalWS = nws; id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                id.shadowCoord = TransformWorldToShadowCoord(i.ws); id.fogCoord = i.fogLight.w; id.vertexLighting = i.fogLight.xyz;
                id.bakedGI = SampleSH(nws); id.shadowMask = half4(1, 1, 1, 1); id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                half4 c = UniversalFragmentPBR(id, sd);
                c.rgb = MixFog(c.rgb, id.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, l));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 Frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
