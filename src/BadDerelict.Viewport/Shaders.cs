namespace BadDerelict.Viewport;

/// <summary>
/// GLSL for desktop GL 3.3 and GLES 3.0 (what Avalonia uses on Windows). Lighting follows the path tracer in BadDerelict.Render, so a
/// ship looks alike in both; what bounces there is a constant here.
/// The picture is stored ready for the screen. What is too bright for a screen goes to a second image, which is blurred into a glow.
/// </summary>
internal static class Shaders
{
    private const string Screen = """
        vec3 aces(vec3 x) { return clamp(x * (x * 2.51 + 0.03) / (x * (x * 2.43 + 0.59) + 0.14), 0.0, 1.0); }
        vec3 toScreen(vec3 light) { return pow(aces(light), vec3(1.0 / 2.2)); }
        // Square roots, because eight bits are too coarse for faint light
        vec3 packGlow(vec3 light) { return sqrt(clamp(light / 9.0, 0.0, 1.0)); }
        vec3 unpackGlow(vec3 c) { return c * c * 9.0; }
        """;

    public const string ObjectVertex = """
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec2 aUv;
        layout(location = 3) in float aTint;
        uniform mat4 uModel, uViewProjection;
        out vec3 vPosition, vNormal;
        out vec2 vUv;
        out float vTint;
        void main() {
            vec4 p = uModel * vec4(aPosition, 1.0);
            vPosition = p.xyz; vNormal = mat3(uModel) * aNormal; vUv = aUv; vTint = aTint;
            gl_Position = uViewProjection * p;
        }
        """;

    public const string DepthFragment = "void main() { }";

    public const string ObjectFragment = Screen + """

        const int MAX_LAMPS = 48;
        in vec3 vPosition, vNormal;
        in vec2 vUv;
        in float vTint;
        uniform vec3 uEye, uColor, uEmissive, uSun, uRim, uPlanet, uAmbient;
        uniform float uMetal, uRough, uAlpha, uExposure, uTexel;
        uniform bool uTextured, uIndoors;
        uniform sampler2D uMapColor, uMapNormal, uMapOrm;
        uniform highp sampler2DShadow uShadow;
        uniform mat4 uShadowMatrix;
        uniform int uLampCount;
        uniform vec4 uLampAt[MAX_LAMPS];    // position, range
        uniform vec4 uLampColor[MAX_LAMPS]; // colour times intensity
        layout(location = 0) out vec4 oColor;
        layout(location = 1) out vec4 oGlow;

        vec3 shade(vec3 n, vec3 v, vec3 l, vec3 power, vec3 f0, vec3 diffuse, float rough) {
            float nl = dot(n, l);
            if (nl <= 0.0) return vec3(0.0);
            vec3 h = normalize(l + v);
            float a = max(0.004, rough * rough), a2 = a * a, nh = max(0.0, dot(n, h)), nv = max(0.02, dot(n, v));
            float dd = nh * nh * (a2 - 1.0) + 1.0, d = a2 / (3.14159 * dd * dd), k = a / 2.0;
            float g = 1.0 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k) * 4.0);
            vec3 f = f0 + (1.0 - f0) * pow(1.0 - max(0.0, dot(h, v)), 5.0);
            return power * nl * (diffuse / 3.14159 + min(f * d * g, vec3(4.0)));
        }

        float sunlit(vec3 n) {
            // Looked up a little off the surface, so that it does not shade itself
            vec4 q = uShadowMatrix * vec4(vPosition + n * uTexel * 1.6 + uSun * uTexel, 1.0);
            vec3 c = vec3(q.xy * 0.5 + 0.5, q.z * 0.5 + 0.5);
            float sum = 0.0, texel = 1.0 / float(textureSize(uShadow, 0).x);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) sum += texture(uShadow, vec3(c.xy + vec2(x, y) * texel, c.z));
            return sum / 9.0;
        }

        vec3 space(vec3 d) {
            float k = clamp((dot(d, uPlanet) - 0.2) * 1.4, 0.0, 1.0);
            return vec3(0.030, 0.034, 0.046) + vec3(0.20, 0.30, 0.44) * k;
        }

        void main() {
            vec3 n = normalize(vNormal), face = n, v = normalize(uEye - vPosition);
            vec3 base = uColor * vTint;
            float rough = uRough, metal = uMetal, open = 1.0;
            if (uTextured) {
                base *= texture(uMapColor, vUv).rgb;
                vec3 orm = texture(uMapOrm, vUv).rgb;
                open = orm.r; rough = clamp(rough * orm.g * 1.4, 0.05, 1.0); metal *= orm.b;
                // Texture directions from how position and uv change across the screen
                vec3 px = dFdx(vPosition), py = dFdy(vPosition); vec2 ux = dFdx(vUv), uy = dFdy(vUv);
                float det = ux.x * uy.y - uy.x * ux.y;
                if (abs(det) > 1e-14) {
                    vec3 t = (px * uy.y - py * ux.y) / det, b = (py * ux.x - px * uy.x) / det;
                    t = normalize(t - n * dot(n, t)); b = normalize(b - n * dot(n, b));
                    vec3 m = texture(uMapNormal, vUv).xyz * 2.0 - 1.0;
                    n = normalize(t * m.x - b * m.y + n * m.z);
                }
            }
            vec3 f0 = mix(vec3(0.04), base, metal), diffuse = base * (1.0 - metal);

            vec3 light = uEmissive;
            float lit = dot(face, uSun) > 0.0 ? sunlit(face) : 0.0;
            if (lit > 0.0) light += lit * shade(n, v, uSun, vec3(5.4, 5.0, 4.5), f0, diffuse, rough);
            vec3 around, mirrored; vec3 r = reflect(-v, n);
            if (uIndoors) { around = uAmbient * (0.8 + 0.2 * n.y); mirrored = uAmbient; }
            else {
                light += shade(n, v, uRim, vec3(0.45, 0.8, 1.35), f0, diffuse, rough);
                around = vec3(0.036, 0.041, 0.055) + vec3(0.20, 0.30, 0.44) * clamp(dot(n, uPlanet) * 0.6 + 0.25, 0.0, 1.0);
                mirrored = mix(space(r), around, rough);
            }
            float nv = max(0.02, dot(n, v));
            vec3 f = f0 + (max(vec3(1.0 - rough), f0) - f0) * pow(1.0 - nv, 5.0);
            light += open * (around * diffuse + mirrored * f);
            for (int i = 0; i < uLampCount; i++) {
                vec3 to = uLampAt[i].xyz - vPosition; float d2 = dot(to, to), range = uLampAt[i].w;
                if (d2 > range * range || dot(to, face) <= 0.0) continue;
                float far = d2 / (range * range);
                light += shade(n, v, to * inversesqrt(d2), uLampColor[i].rgb * (1.0 - far * far) / max(0.05, d2), f0, diffuse, rough);
            }
            light *= uExposure;
            // Glass: hardly there, except for what it mirrors at a shallow angle
            float solid = uAlpha < 1.0 ? clamp(uAlpha + 0.4 * pow(1.0 - nv, 5.0), 0.0, 1.0) : 1.0;
            oColor = vec4(toScreen(light), solid); oGlow = vec4(packGlow(max(light - 1.4, 0.0)), solid);
        }
        """;

    /// <summary>One triangle that covers the screen.</summary>
    public const string ScreenVertex = """
        out vec2 vAt;
        void main() { vec2 p = vec2(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0); vAt = p; gl_Position = vec4(p, 1.0, 1.0); }
        """;

    /// <summary>Stars, nebula and the planet below; the path tracer's sky, from a lower orbit.</summary>
    public const string SkyFragment = Screen + """

        in vec2 vAt;
        uniform vec3 uAhead, uRight, uUp, uPlanet, uSun;
        uniform float uExposure;
        layout(location = 0) out vec4 oColor;
        layout(location = 1) out vec4 oGlow;
        const float SIZE = 1.2;
        uint mixup(inout uint s) { s = s * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
        float cell(vec3 c) {
            uint s = uint(int(c.x)) * 73856093u ^ uint(int(c.y)) * 19349663u ^ uint(int(c.z)) * 83492791u;
            mixup(s); return float(mixup(s)) / 4294967808.0;
        }
        float fbm(vec3 p) {
            float v = 0.0, a = 0.5;
            for (int o = 0; o < 6; o++) {
                vec3 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f);
                v += a * mix(mix(mix(cell(i), cell(i + vec3(1, 0, 0)), f.x), mix(cell(i + vec3(0, 1, 0)), cell(i + vec3(1, 1, 0)), f.x), f.y),
                             mix(mix(cell(i + vec3(0, 0, 1)), cell(i + vec3(1, 0, 1)), f.x), mix(cell(i + vec3(0, 1, 1)), cell(i + vec3(1, 1, 1)), f.x), f.y), f.z);
                a *= 0.5; p = p * 2.03 + vec3(1.7, 9.2, 3.1);
            }
            return v;
        }
        void main() {
            vec3 d = normalize(uAhead + uRight * vAt.x + uUp * vAt.y);
            float edge = acos(clamp(dot(d, uPlanet), -1.0, 1.0)) - SIZE;
            vec3 c = vec3(0.16, 0.42, 1.0) * (edge > 0.0 ? exp(-edge * 38.0) : 0.42 * exp(edge * 9.0) + 0.10) * 0.8;
            if (edge > 0.0) {
                float dust = pow(max(0.0, fbm(d * 3.1 + 7.0) - 0.42) * 2.6, 2.0);
                c += vec3(0.0035, 0.0045, 0.008) + vec3(0.03, 0.05, 0.10) * dust;
                vec3 q = d * 420.0, i = floor(q); float h = cell(i);
                if (h > 0.985) c += max(0.0, 1.0 - length(q - i - 0.5) * 3.4) * (h - 0.985) * 95.0;
            } else {
                float R = sin(SIZE), b = dot(d, uPlanet), t = b - sqrt(max(0.0, b * b - 1.0 + R * R));
                vec3 p = (d * t - uPlanet) / R;
                float w = fbm(p * 4.0), cloud = fbm(p * 13.0 + w * 2.4), land = fbm(p * 5.0 + 31.0);
                vec3 ground = mix(vec3(0.012, 0.055, 0.13), vec3(0.10, 0.085, 0.06), clamp((land - 0.52) * 9.0, 0.0, 1.0));
                ground = mix(ground, vec3(0.62, 0.66, 0.72), clamp((cloud - 0.47) * 4.2, 0.0, 0.92));
                c += ground * (0.12 + 0.75 * max(0.0, dot(p, normalize(uSun - uPlanet * 0.35))));
            }
            oColor = vec4(toScreen(c * uExposure), 1.0); oGlow = vec4(0.0, 0.0, 0.0, 1.0);
        }
        """;

    /// <summary>Blurs the glow in one direction.</summary>
    public const string BlurFragment = Screen + """

        in vec2 vAt;
        uniform sampler2D uImage;
        uniform vec2 uStep;
        out vec4 oColor;
        void main() {
            vec2 at = vAt * 0.5 + 0.5; vec3 sum = vec3(0.0); float total = 0.0;
            for (int i = -6; i <= 6; i++) {
                float w = exp(-float(i * i) / 14.0); sum += unpackGlow(texture(uImage, at + uStep * float(i)).rgb) * w; total += w;
            }
            oColor = vec4(packGlow(sum / total), 1.0);
        }
        """;

    public const string FinishFragment = Screen + """

        in vec2 vAt;
        uniform sampler2D uImage, uGlow;
        uniform float uGlowStrength, uBlackout;
        out vec4 oColor;
        void main() {
            vec2 at = vAt * 0.5 + 0.5;
            vec3 c = texture(uImage, at).rgb, g = toScreen(unpackGlow(texture(uGlow, at).rgb) * uGlowStrength);
            c = 1.0 - (1.0 - c) * (1.0 - g);
            // A trace of noise hides steps in dark gradients
            c += (fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
            oColor = vec4(c * (1.0 - uBlackout), 1.0);
        }
        """;
}
