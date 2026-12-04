// The camera effect of customeffect.bb: every other band of uBand rows (counted from the top) at 60%, and the
// picture times the colour uTint.
uniform float uBand = 4.0;
uniform vec3 uTint = vec3(1.0);

vec4 effect(vec2 uv)
{
    vec4 c = picture(uv);
    float row = floor(topDown(uv).y * uPictureSize.y);
    float dark = mod(floor(row / uBand), 2.0) < 1.0 ? 0.6 : 1.0;
    return vec4(c.rgb * uTint * dark, 1.0);
}
