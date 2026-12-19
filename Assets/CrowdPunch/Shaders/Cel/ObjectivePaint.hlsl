#ifndef CROWD_PUNCH_OBJECTIVE_PAINT
#define CROWD_PUNCH_OBJECTIVE_PAINT
#ifdef UNITY_DOTS_INSTANCING_ENABLED
UNITY_DOTS_INSTANCING_START(UserPropertyMetadata)
    UNITY_DOTS_INSTANCED_PROP(float, _ObjectivePaint)
UNITY_DOTS_INSTANCING_END(UserPropertyMetadata)

float ObjectiveFinish()
{
    return UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_CUSTOM_DEFAULT(float, _ObjectivePaint, 0.0);
}

// A soft pixel of coverage keeps the narrow painted cuts quiet in motion.
half PaintBand(float distance, float width)
{
    float aa = max(.001, .6 * fwidth(distance));
    return 1 - smoothstep(width-aa, width+aa, abs(distance));
}

half3 PaintObjective(half3 color, float3 p, half3 normalOS, float finish)
{
    // Match ObjectivePaint.cs. All markings follow the individual moving pieces.
    const float shutter=2, opening=3, strike=4, cart=5, armour=6, lens=7, dock=8, pillar=9;
    const float gateWall=10, gateBlock=11;
    half3 light = sqrt(saturate(color)) * half3(1.0,.91,.72);
    half3 ink = color * half3(.39,.46,.61);
    half3 gold = half3(1,.63,.17);
    if (finish == pillar)
    {
        // The fitted pillars have metre-space vertices with their pivot on the ground.
        half cut = PaintBand(abs(p.y-8.7)-.38,.075);
        half lip = PaintBand(abs(p.y-8.7)-.49,.045);
        half plane = smoothstep(.3,.37,normalOS.y + .32*normalOS.x);
        return lerp(color*lerp(.90,1.08,plane) + light*(.24*plane+.33*lip),ink,cut);
    }

    half3 n = abs(normalOS);
    float4x4 m = GetObjectToWorldMatrix();
    float3 size = float3(length(m._m00_m10_m20),length(m._m01_m11_m21),length(m._m02_m12_m22));
    if (finish == gateWall)
    {
        // The side walls meet the central gate at +/-1m. Both wall meshes pivot at floor height.
        float height = p.y*size.y;
        float x = abs(TransformObjectToWorld(p).x);
        float cut = frac((x-1)*.5+.5)-.5;
        half joint = PaintBand(cut,.014);
        half cap = smoothstep(1.50,1.53,height);
        half trim = PaintBand(height-1.42,.032);
        float chevron = x - .72*abs(height-.84);
        half guide = (PaintBand(chevron-1.38,.085)+PaintBand(chevron-1.85,.085))
            * (1-smoothstep(.35,.39,abs(height-.84)));
        color = lerp(color,ink, .53*PaintBand(height-.84,.46));
        color += light*(.33*cap + .24*PaintBand(cut-.026,.014));
        color = lerp(color,ink,joint*.8);
        return lerp(color,gold,.44*trim+.85*guide);
    }
    // Unit-box faces, including the bevelled plates and tapered cargo bins.
    bool top = n.y >= max(n.x,n.z);
    float2 uv = top ? p.xz : (n.x > n.z ? p.zy : p.xy);
    float2 span = top ? size.xz : (n.x > n.z ? size.zy : size.xy);
    float2 inside = (.5-abs(uv))*span;
    float edge = min(inside.x,inside.y);
    float bevel = min(.064,min(span.x,span.y)*.14);
    half upper = step(0,inside.y < inside.x ? uv.y : -uv.x);
    half lip = PaintBand(edge-.63*bevel,.61*bevel);
    half bevelLight = lip*upper;
    half bevelShade = lip*(1-upper);

    // Flat painted shadow at the foot and a warm, broken highlight along the cut.
    float diagonal = uv.y - .37*uv.x;
    half facet = smoothstep(-.30,-.26,diagonal);
    color *= lerp(half3(.73,.78,.89),half3(1.08,1.06,1.04),facet);
    color += light*(.06 + .36*bevelLight);
    color = lerp(color,ink,bevelShade*.82);

    if (finish == gateBlock)
    {
        color += light*half3(.33,.21,.08);
    }
    else if (finish == shutter || finish == opening)
    {
        // Continuous bands join the moving slats. Only the two ends carry bright gold.
        half rail = PaintBand(abs(p.y)-.395,.044);
        half trim = PaintBand(abs(p.y)-.35,.009);
        color = lerp(color,ink,rail*.78);
        color += light*trim*.58;
        if (finish == opening)
        {
            half stripe = PaintBand(p.x,.17);
            color = lerp(color,gold,stripe*.85);
            color += half3(.5,.4,.21)*rail;
        }
    }
    else if (finish == dock)
    {
        // Stay in the socket's current hue, including its green locked state.
        color += light*(.34 + .45*bevelLight);
    }
    else if (finish == lens)
    {
        color += sqrt(saturate(color))*.48;
    }
    else if (finish == armour || finish == strike || finish == cart)
    {
        half seam = PaintBand(edge-.102,.018);
        color = lerp(color,ink,.68*seam);
        if (finish == armour)
        {
            // Chamfered corner flashes leave the central bolt and damage cracks clear.
            half corner = PaintBand(inside.x+inside.y-.29,.038);
            color += light*(.48*corner + .19*PaintBand(diagonal-.17,.073));
        }
        else if (!top && (n.z > .8 || min(span.x,span.y) > 2))
        {
            float2 q = uv * 2;
            float d = abs(q.x) + (finish == cart ? .82 : .78)*abs(q.y);
            half emblem = PaintBand(d-.38, .085);
            half inner = PaintBand(d,.13);
            half3 accent = finish == cart ? half3(.065,.106,.16) : gold;
            color = lerp(color,accent,.91*max(emblem,inner));
        }
    }

    // A single short reflection on exposed enamel, with a long rest between passes.
    if (finish == lens || finish == strike || finish == cart)
    {
        float sweep = frac(_Time.y*.2)*8 - 1;
        half shine = PaintBand(diagonal-sweep,.07);
        color += light*shine*(finish == lens ? .42 : .18);
    }
    return color;
}
#endif
#endif
