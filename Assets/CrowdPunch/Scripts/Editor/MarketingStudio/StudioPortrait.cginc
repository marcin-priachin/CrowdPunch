// The fighter has a single painted 2048 atlas. Work in its original texel
// coordinates so mip selection and output resolution don't move the pupils.
float3 FighterEyes(float3 lit, float2 uv, float3 paint, float shadow)
{
    float2 at = uv * 2048;
    bool left = at.x < 1024;
    float2 d = at - (left ? float2(829.1, 108.1) : float2(1226.2, 108.5));
    float2 axis = left ? float2(.59, .807) : float2(.403, .915);
    float2 up = left ? float2(-axis.y, axis.x) : float2(axis.y, -axis.x);
    float2 eye = float2(dot(d, axis) * (left ? 1 : -1), dot(d, up));
    float2 lid = eye / float2(11.9, 5.3);
    // Keep the tear duct in shadow where the socket meets the nose.
    float inner = (left ? 1 : -1) * lid.x;
    float opening = length(lid) + .11 * abs(lid.x * lid.y);
    float edge = clamp(fwidth(opening) * .55, .045, .34);
    float mask = 1 - smoothstep(.93 - edge, 1 + edge, opening);
    mask *= 1 - smoothstep(.56, .94, inner);
    float socket = (1 - smoothstep(1, 1.8, opening)) * smoothstep(-.4,.65,lid.y);
    // The two atlas islands are sheared in opposite directions at the nose.
    // Undo that shear for the cornea while following the painted eyelid contour.
    float2 roundEye = float2(eye.x + (left ? .36 : -.42) * eye.y,
                             eye.y + (left ? .4 : -.48) * eye.x);
    float2 iris = (roundEye - _Eyes.xy * float2(3.6,1.8)) / float2(5.05,5.25);
    float r = length(iris);
    float aa = clamp(fwidth(r) * .48, .035, .3);
    if (_Matte > 0)
    {
        // Draw a continuous dark lid over the original white flecks on the
        // atlas. The inner corner ends before the UVs turn towards the nose.
        float innerEdge = max(opening, inner * 1.7 + .28);
        float sclera = 1 - smoothstep(.93-edge, .93+edge, innerEdge);
        float outline = 1 - smoothstep(1.03-edge, 1.17+edge, max(opening, inner * 1.36));
        float3 ink = lerp(float3(.29,.133,.066),float3(.091,.039,.028),smoothstep(-.8,.4,lid.y));
        float3 colour = lerp(lit * (1 - .18 * socket), ink, outline);
        float3 irisPaint = lerp(float3(.29,.13,.057), float3(.051,.026,.018),
            smoothstep(.70-aa,.76+aa,r));
        irisPaint = lerp(float3(.028,.018,.018), irisPaint, smoothstep(.51-aa,.51+aa,r));
        float3 whitePaint = lerp(float3(.926,.89,.796), float3(.66,.534,.43), smoothstep(.08,.38,lid.y));
        float visibleWhite = smoothstep(.97-aa,.97+aa,r) * smoothstep(.14,.55,iris.x * (left ? -1 : 1));
        float3 eyePaint = lerp(irisPaint, whitePaint, visibleWhite);
        float dotRadius = length(iris - float2(-.15,.18));
        eyePaint += _Eyes.z * (1 - smoothstep(.11,.18,dotRadius)) * (1-smoothstep(.35,.52,r));
        return lerp(colour, eyePaint, sclera);
    }
    // A convex corneal normal gives the glint a different response from the painted iris.
    float3 cornea = normalize(float3(iris.xy, -1.55));
    float3 halfDir = normalize(_Direction.xyz + float3(0,0,-1.3));
    float glint = pow(saturate(dot(cornea,halfDir)), 90);
    float3 white = lerp(float3(.96,.945,.88), float3(.51,.43,.42), saturate(opening * opening * .5 + .48 * lid.y));
    float3 brown = lerp(float3(.57,.306,.11), float3(.125,.054,.03), smoothstep(-.86,.52,iris.y));
    brown *= .66 + .34 * saturate(paint.r * 3);
    brown = lerp(brown, float3(.05,.024,.021), smoothstep(.70,.92,r));
    brown = lerp(float3(.026,.015,.02), brown, smoothstep(.47-aa,.47+aa,r));
    float3 eyeColor = lerp(brown,white,smoothstep(.94-aa,.94+aa,r));
    eyeColor *= (1 - .5 * smoothstep(.12,.85,lid.y)) * (1 - .33 * shadow);
    eyeColor += _Eyes.z * (glint + .075 * smoothstep(.2,.8,iris.y)) * float3(1,.98,.92);
    return lerp(lit * (1 - .18 * socket), eyeColor, mask);
}

float3 MattePaint(float2 uv, float3 paint)
{
    // Sharpen at the selected mip level, limiting contrast at island borders.
    float2 stepUV = max(abs(_MainTex_TexelSize.xy), fwidth(uv) * .6);
    float bias = -_Detail;
    float3 nearPaint = .25 * (
        Source(uv + float2(stepUV.x,0), bias).rgb + Source(uv - float2(stepUV.x,0), bias).rgb +
        Source(uv + float2(0,stepUV.y), bias).rgb + Source(uv - float2(0,stepUV.y), bias).rgb);
    float3 delta = clamp(paint - nearPaint, -.042, .042);
    float3 sharp = saturate(paint + _Detail * (delta * .79 + (paint - .36) * .07));
    // Steepen the painted transition from dark brow and beard to warm skin.
    // Avoid sharpening the dark side of a UV seam into a bright fringe.
    float hairEdge = smoothstep(.11,.35,paint.r) * (1-smoothstep(.35,.64,paint.r));
    float3 ink = lerp(sharp * .58, sharp * 1.17, smoothstep(.32,.44,paint.r));
    return lerp(sharp, ink, _Detail * hairEdge);
}

float3 Portrait(Varyings i, float3 n, float3 paint, float shadow)
{
    if (_Matte > 0)
    {
        if (_Fighter > 0) paint = MattePaint(i.uv, paint);
        // Flat, warm midtones and graphic shadow shapes. The key controls the
        // band boundaries. Only a narrow edge blends to prevent staircase aliasing.
        float diffuse = dot(n, _Direction.xyz);
        float edge = max(.65 * fwidth(diffuse), _Softness * .32);
        float middle = smoothstep(.005-edge,.005+edge,diffuse);
        float bright = smoothstep(.48-edge,.48+edge,diffuse);
        float3 tone = _Fill.rgb + _Key.rgb * (.19 + .409 * middle + .212 * bright);
        tone *= lerp(float3(1,.875,.82), float3(1,1,1), middle);
        tone *= 1 - shadow * middle;
        float3 flatPaint = paint * tone;
        if (_Fighter > 0) flatPaint = FighterEyes(flatPaint, i.uv, paint, shadow);
        return flatPaint * _Top.rgb;
    }
    // Identify skin, cotton, dark hair and leather in the fighter's shared palette.
    float skin = smoothstep(.32,.68,paint.r) * smoothstep(.08,.2,paint.r-paint.b) * _Fighter;
    float fabric = smoothstep(.46,.71,paint.b) * smoothstep(.53,.71,paint.g) * _Fighter;
    float hair = (1 - smoothstep(.09,.195,max(paint.r,paint.b))) * _Fighter;
    float leather = (1 - skin) * smoothstep(.06,.17,paint.r-paint.b) * _Fighter;
    float3 bump = UnpackNormal(tex2D(_BumpMap, i.uv));
    float3 t = i.tangent.xyz - n * dot(i.tangent.xyz,n);
    t *= rsqrt(max(dot(t,t),.000001));
    float3 b = cross(n,t) * i.tangent.w;
    float detail = (.19 + .18 * hair) * (1 - .75 * skin) * (1 - .8 * fabric);
    n = normalize(n + (t * bump.x + b * bump.y) * _Detail * detail);
    float nl = dot(n, _Direction.xyz);
    float width = max(_Softness * (1 + 1.15 * fabric), fwidth(nl) * .85);
    shadow *= 1 - .38 * fabric;
    float key = .065 + .095 * saturate(nl + .3)
        + .51 * smoothstep(.02-width, .02+width,nl)
        + .285 * smoothstep(.68-width,.68+width,nl);
    float fill = .72 + .46 * saturate(.38 + dot(n, _FillDir.xyz));
    float rim = pow(1 - saturate(abs(n.z)), 2.4) * saturate(.28 + dot(n,_RimDir.xyz));
    float3 bounce = float3(.105,.047,.022) * skin * saturate(.42-n.y);
    float3 colour = paint * (_Fill.rgb * fill + bounce + _Key.rgb * key * (1-shadow));
    float3 h = normalize(_Direction.xyz + float3(0,0,-1.05));
    float shine = pow(saturate(dot(n,h)), 14 + 19 * leather);
    float strand = pow(saturate(1 - abs(dot(h,b))), 5) * smoothstep(.04,.64,nl);
    float specular = shine * (.016 + .081 * skin + .17 * leather + .08 * hair) + .105 * strand * hair;
    colour += _Highlights * specular * (1-shadow) * _Key.rgb;
    colour += rim * _Rim.rgb * (.73 + .33 * hair);
    if (_Fighter > 0) colour = FighterEyes(colour, i.uv, paint, shadow);
    return colour * _Top.rgb;
}
