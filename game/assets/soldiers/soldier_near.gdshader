// soldier.gdshader with weave, creases and pores, for whoever is close to the camera: SoldierBody.Near.
shader_type spatial;
render_mode diffuse_lambert, cull_disabled;                                 // dry: light that wraps round a fold made wax of him; collars and boot tongues have no inner side of their own
#define CLOSE_UP
#include "soldier.gdshaderinc"
