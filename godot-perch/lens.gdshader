shader_type canvas_item;
render_mode unshaded;

uniform sampler2D plumage : source_color, filter_linear;
uniform vec2 pan;
uniform float blur = 0.;
uniform bool photograph = false;
uniform bool idle = false;
uniform float phase = 0.;

vec4 bird_sample(vec2 uv) {
	vec4 c = texture(plumage, uv);
	return vec4(c.rgb * c.a, c.a);
}

void fragment() {
	vec2 centered = UV - .5;
	float r = length(centered);
	if (!photograph && r > .5) discard;
	vec2 p = centered * (photograph ? vec2(440.,384.) : vec2(600.)) + vec2(300.) - pan;
	vec3 base = texture(TEXTURE, (p + 200.) / 1000.).rgb;
	if (idle && p.y > 320. && p.y < 445. && abs(p.x-206.) < 76.) {
		float shimmer = pow(max(0.,sin(p.y*.64 + sin(p.x*.037+phase))),24.);
		base += vec3(.16,.14,.08) * shimmer * (1. - smoothstep(26.,76.,abs(p.x-206.)));
	}
	vec2 pt = p - vec2(331.,422.);
	float a = idle ? sin(phase*1.2)*.019 + pow(max(cos(phase*.7),0.),16.)*.12 : 0.;
	pt = mat2(vec2(cos(a),-sin(a)),vec2(sin(a),cos(a))) * pt;
	vec2 b = (pt + vec2(250.,316.)) / vec2(500.,400.);
	vec4 bird = vec4(0.);
	if (b.x > 0. && b.y > 0. && b.x < 1. && b.y < 1.) {
		bird = bird_sample(b);
		if (blur > 0.) {
			for(int i=1;i<=24;i++) {
				float t = float(i)*2.39996;
				vec2 offset = vec2(cos(t),sin(t)) * sqrt(float(i)/24.) * blur;
				bird += bird_sample(b + offset / vec2(500.,400.));
			}
			bird /= 25.;
		}
	}
	vec3 c = base * (1.-bird.a) + bird.rgb;
	if (!photograph) c *= 1. - .31 * smoothstep(.34,.51,r);
	COLOR = vec4(c, photograph ? 1. : 1.-smoothstep(.495,.5,r));
}
