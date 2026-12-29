// mgfxc defines OPENGL for the DesktopGL profile. WindowsDX uses shader model 4.
// Declare varying fields before Position to match the DirectX pixel shader input registers.
#ifdef OPENGL
#define VS_PROFILE vs_3_0
#define PS_PROFILE ps_3_0
#define POSITION_OUT POSITION0
#define COLOR_OUT COLOR0
#else
#define VS_PROFILE vs_4_0
#define PS_PROFILE ps_4_0
#define POSITION_OUT SV_Position
#define COLOR_OUT SV_Target
#endif
