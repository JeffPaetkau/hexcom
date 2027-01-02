// Roofs: as the walls, and they dissolve.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#define DISSOLVES
#include "site_wall.gdshaderinc"
