            float foilLine(float d,float width) { float aa=max(.002,fwidth(d));return 1-smoothstep(width-aa,width+aa,abs(d)); }
            float cell(float x) {return abs(frac(x+.5)-.5);}

void SignatureInk(float profile,float x,float y,float side,float t,float h,float k,out float a,out float b,out float3 lo,out float3 hi)
{
                // Fold the pattern over the spine of the receiver. No UVs or world-space drift.
                y=lerp(y,.7+.42*side,smoothstep(.72,.99,y));
                a=0; b=0;
                lo=float3(.035,.46,.91); hi=float3(.34,1,.98);
                if(profile<.5) { // Unlimited Access: paired loops and a travelling antinode
                    float s=sin(14*x-t*.65)*.18; a=max(foilLine(y-.5-s,.024),foilLine(y-.5+s,.024)); b=foilLine(cell(2.2*x-t*.17),.085)*a;
                } else if(profile<1.5) { // Compound Interest: exposure follows accepted damage ramp, not button-down time
                    a=foilLine(cell(y*3.1+.5*x),.090); b=foilLine(cell(x*9-y*2.7-t*(.25+h*.4)),.16)*a;
                    float heat=h*smoothstep(-.2,.83,x);
                    a=max(a,.18+.18*smoothstep(.15,.80,x));
                    lo=lerp(float3(.025,.13,.64),float3(1,.055,.025),heat);hi=lerp(float3(.16,.49,1),float3(1,.32,.11),heat);
                } else if(profile<2.5) { // Carryover: two displaced crests, echo launches brighten the second
                    float q=frac(x*1.65-t*.18); a=foilLine(y-.33-q*.24,.025)*(.5+.5*q);b=foilLine(y-.52-q*.24,.022)*(.52+.48*k);
                    lo=float3(.08,.27,.87);hi=float3(.22,.91,1);
                } else if(profile<3.5) { // Backdraft: reversing chevrons
                    float bend=.46+.11*sin(8*x+.7)+.035*sin(16*x-t*.22);
                    a=foilLine(y-bend,.030);b=foilLine(y-bend-.043-.016*sin(11*x+t*.38),.012);
                    b=max(b,a*foilLine(cell(1.6*x+t*.34),.16));
                    lo=float3(.68,.012,.046);hi=float3(1,.16,.10);
                } else if(profile<4.5) { // Held Order: cold seam closes to an aligned bracer during hold
                    float centre=.5+.13*(1-h);a=max(foilLine(y-centre,.015),foilLine(y-(1-centre),.015));b=foilLine(abs(x-.70)+abs(y-.5)-(.12-.075*h),.021);
                    lo=float3(.12,.23,.49);hi=float3(.70,.89,1);
                } else if(profile<5.5) { // Floor Manager: fork with a shared trunk
                    float d=.20*smoothstep(.27,.67,x);a=max(foilLine(y-.5-d,.030),foilLine(y-.5+d,.030));
                    a=max(a,foilLine(y-.5+d*.33,.013)*smoothstep(.31,.67,x));b=foilLine(cell(2.4*x-t*.42),.095)*a;
                    lo=float3(.025,.52,.33);hi=float3(.36,1,.64);
                } else if(profile<6.5) { // Remote Approval: rings radiate from a seal
                    float r=length(float2((x-.59)*1.25,(y-.5)*.64));a=foilLine(cell(r*5.2-t*.24),.072);b=foilLine(r-.125,.020);
                    lo=float3(.51,.035,.15);hi=float3(1,.31,.31);
                } else if(profile<7.5) { // Chain of Custody: alternating links and moving closed nodes
                    float u=x*3.1;float q=frac(u);float z=saturate((abs(q-.5)-.22)*4.55);
                    float wire=.34+.29*z; a=foilLine(y-wire,.014);
                    float2 n=float2(min(abs(q-.28),abs(q-.72))*.88,y-wire);
                    float d=max(abs(n.x)*.866+.5*abs(n.y),abs(n.y)); b=(1-smoothstep(.040,.052,d))*(.72+.28*cos(u*3.5-t));
                    lo=float3(.36,.13,.72);hi=float3(.12,.91,1);
                } else if(profile<8.5) { // Cut the Corner: deliberately square elbows, not a straight racing stripe
                    float2 p=float2((x-.59)*1.9,(y-.53));float rad=length(p);
                    float arc=.32+.68*smoothstep(-.32,.76,cos(atan2(p.y,p.x)*2.0-t*.28));a=foilLine(rad-.37,.029)*arc;
                    float lane=.48+.11*smoothstep(.60,.82,x);a=max(a,foilLine(y-lane,.023)*smoothstep(.27,.48,abs(x-.59)));
                    b=foilLine(rad-.417,.011)*arc;
                    lo=float3(.016,.44,.49);hi=float3(.22,.99,.81);
                } else { // Warrant: engraved faceted warrant stamp + migrating interference fringe
                    float2 p=float2((x-.56)*1.27,(y-.53)*.63); float d=length(p);
                    a=max(foilLine(d-.17,.010),foilLine(d-.14,.007));float slash=p.x-p.y*.57;
                    b=max(foilLine(slash-.027,.011),foilLine(slash+.017,.011))*(1-smoothstep(.050,.069,abs(p.y)));
                    a=max(a,.43*foilLine(y-.5-.085*sin(x*14+t*.2),.023)*smoothstep(.12,.2,d));
                    a=max(a,foilLine(d-.188,.007)*smoothstep(.18,.65,cos(atan2(p.y,p.x)*38)));
                    float v=.5+.5*cos(t*.85+x*18);lo=lerp(float3(.50,.018,.12),float3(.39,.055,.72),v);hi=float3(1,.14,.56);
                }
}
