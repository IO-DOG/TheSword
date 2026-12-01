// 왕좌(81~100층) 몬스터의 윤곽 빛(12-01 오너 "몬스터 윤곽에만 약한 빛") — MonsterRim 이 그림을 한 점씩 민 사본 넷에 건다.
// 그림 모양(알파)만 쓰고 색은 정점 색(SpriteRenderer.color)을 더한다. 몸 재질(HalfSpriteShadow)처럼 알파 0.5 아래는 잘라 낸다 —
// 안 자르면 몸이 안 그리는 반투명 칼날·날개 끝이 네 겹으로 하얗게 떴다. 깊이는 안 쓰고 몸의 깊이에 가려 둘레만 남는다.
Shader "TheSword/MonsterRim"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sprite", 2D) = "white" {}
        _Cutoff ("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                clip(a - _Cutoff);
                return i.color;
            }
            ENDHLSL
        }
    }
}
