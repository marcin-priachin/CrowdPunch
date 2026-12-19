#ifndef CROWD_PUNCH_COURT_BOUNDARY_INCLUDED
#define CROWD_PUNCH_COURT_BOUNDARY_INCLUDED
float4 _Court; // center xz, segment count, round wall radius
float4 _Segments[20]; // start and delta in world XZ

// Signed metres inside the playable wall and the nearest panel's tangent coordinate.
float Boundary(float2 p, out float along)
{
    float2 local = p-_Court.xy;
    if (_Court.w > 0)
    {
        // The boss runs on the wider disk beyond the 64 tangent wall panels.
        float angle = atan2(local.y,local.x+1e-6);
        float panel = 6.2831853/64;
        along = angle*(24*5/6.2831853);
        return _Court.w-length(local)*cos(angle-round(angle/panel)*panel);
    }
    float nearest = 1e10, side = 1;
    along = 0;
    // Clamp to the segment ends so the two indented walls in 37 do not
    // extend their paint across the opposite half of the floor.
    for (int i=0; i<(int)_Court.z; i++)
    {
        float4 edge = _Segments[i];
        float2 rel = p-edge.xy;
        float invLength = rsqrt(dot(edge.zw,edge.zw));
        float2 tangent = edge.zw*invLength;
        // Subtract the closest world point once. Both walls at a recessed corner
        // must agree on distance or their trim coordinates alternate per pixel.
        float2 closest = edge.xy+edge.zw*saturate(dot(rel,tangent)*invLength);
        float2 delta = p-closest;
        float dist = dot(delta,delta);
        if (dist<nearest)
        {
            nearest = dist;
            side = dot(rel,float2(-tangent.y,tangent.x))<0 ? -1 : 1;
            along = dot(local,tangent);
        }
    }
    return side*sqrt(nearest);
}
#endif
