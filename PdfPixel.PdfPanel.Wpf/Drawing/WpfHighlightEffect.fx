// Multiplies the content by the highlight color. The content is premultiplied, the color is not: a color c of alpha a
// scales the content by lerp(1, c, a), which is 1 - a + c × a.
// Compiled with: fxc /T ps_2_0 /E main /Fo WpfHighlightEffect.ps WpfHighlightEffect.fx

sampler2D content : register(s0);
float4 highlightColor : register(c0);

float4 main(float2 position : TEXCOORD) : COLOR
{
    float4 contentColor = tex2D(content, position);
    float3 factor = 1 - highlightColor.a + (highlightColor.rgb * highlightColor.a);

    return float4(contentColor.rgb * factor, contentColor.a);
}
