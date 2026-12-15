// Monitor panel for the VRChat video player (AVPro writes the video into _MainTex).
// Off / no video: a dark glossy panel that still shows reflections. Works on PC and Quest (world shaders are not restricted).
Shader "Clubroom/VideoScreen"
{
    Properties
    {
        _MainTex ("Video (set by VRCAVProVideoScreen)", 2D) = "black" {}
        _Emission ("Brightness", Range(0, 3)) = 1
        _Glossiness ("Panel Smoothness", Range(0, 1)) = 0.85
        _PanelColor ("Panel Color (off)", Color) = (0.008, 0.008, 0.009, 1)
        [Toggle(APPLY_GAMMA)] _ApplyGamma ("Apply Gamma (video looks washed out)", Float) = 0
        [Toggle] _FlipY ("Flip Vertically (video upside down)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard nolightmap nodynlightmap noforwardadd
        #pragma target 3.0
        #pragma multi_compile_local __ APPLY_GAMMA
        sampler2D _MainTex;
        half _Emission, _Glossiness, _FlipY;
        fixed4 _PanelColor;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_MainTex;
            if (_FlipY > 0.5) uv.y = 1.0 - uv.y;
            fixed3 v = tex2D(_MainTex, uv).rgb;
        #if APPLY_GAMMA
            v = pow(v, 2.2);
        #endif
            o.Albedo = _PanelColor.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Emission = v * _Emission;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
