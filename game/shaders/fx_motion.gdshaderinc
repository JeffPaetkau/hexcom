// The flight of a burst of small things, worked out from its age alone: nothing is simulated or remembered, so a burst costs one draw
// and looks the same however fast it is played.

uniform float age = 0.0;
uniform float seed = 0.0;
uniform vec3 origin;
uniform vec3 ahead = vec3(0.0, 1.0, 0.0);   // the middle of the spray
uniform float spread = 0.5;         // 0 straight ahead, 1 half a sphere
uniform float ring = 0.0;           // 1 sprays outwards along the ground instead
uniform float level = 0.0;          // 1 keeps them from going up or down: thrown flat
uniform vec2 speed = vec2(1.0, 4.0);
uniform vec2 life = vec2(0.3, 0.8);
uniform float drag = 1.0;
uniform float gravity = 9.8;        // down; less than nothing rises
uniform float births = 0.0;         // seconds over which they set off
uniform float scatter = 0.05;       // metres round the origin they start in
uniform vec3 wind = vec3(0.0);
uniform float ground = -1000.0;     // height they stop at
uniform float bounce = 0.3;

vec4 random4(float n) {
	vec4 p = fract(vec4(n + seed * 17.13) * vec4(0.1031, 0.1030, 0.0973, 0.1099));
	p += dot(p, p.wzxy + 33.33);
	return fract((p.xxyz + p.yzzw) * p.zywx);
}

struct Flight {
	vec3 at;
	vec3 velocity;
	float t;        // 0 to 1 through its life; outside that it is not there
	float seconds;
	vec4 dice;
	vec4 dice2;
};

Flight fly(int id) {
	Flight f;
	f.dice = random4(float(id) * 7.31 + 1.7);
	f.dice2 = random4(float(id) * 3.77 + 91.3);
	float t = age - f.dice.w * births;
	float lasts = mix(life.x, life.y, f.dice.z);
	f.t = t / lasts;
	t = clamp(t, 0.0, lasts);
	f.seconds = t;

	vec3 side = normalize(abs(ahead.y) < 0.95 ? cross(ahead, vec3(0.0, 1.0, 0.0)) : vec3(1.0, 0.0, 0.0));
	vec3 other = cross(ahead, side);
	float turn = f.dice.x * 6.2831853;
	float lean = acos(1.0 - f.dice.y * spread);
	vec3 out_ = side * cos(turn) + other * sin(turn);
	vec3 way = mix(ahead * cos(lean) + out_ * sin(lean), normalize(out_ + ahead * (0.05 + 0.25 * f.dice.y)), ring);

	way.y *= 1.0 - level;
	vec3 v = way * mix(speed.x, speed.y, f.dice2.x * f.dice2.x * 0.6 + f.dice2.x * 0.4);
	float k = max(drag, 0.01);
	float e = exp(-k * t);
	vec3 pull = (vec3(0.0, -gravity, 0.0) + wind * k) / k;
	f.at = origin + (f.dice2.yzw - 0.5) * 2.0 * scatter + (v - pull) * (1.0 - e) / k + pull * t;
	f.velocity = (v - pull) * e + pull;
	if (f.at.y < ground) {
		f.at.y = ground + (ground - f.at.y) * bounce * (1.0 - f.t);
		f.velocity.y = abs(f.velocity.y) * bounce;
	}
	return f;
}
