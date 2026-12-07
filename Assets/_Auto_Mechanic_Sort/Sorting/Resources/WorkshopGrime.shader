Shader "LabSorting/WorkshopGrime"
{
    Properties { _Amount ("Grime", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            float _Amount;
            CBUFFER_END
            Varyings vert(Attributes v) { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p=i.uv*2-1;
                float edge=1-smoothstep(.35,1,length(p));
                float grain=frac(sin(dot(floor(i.uv*53),float2(12.9898,78.233)))*43758.5453);
                float mottling=.65+.35*sin(p.x*13+sin(p.y*11))*sin(p.y*9);
                return half4(.16,.12,.075,edge*mottling*(.17+.10*grain)*_Amount);
            }
            ENDHLSL
        }
    }
}
