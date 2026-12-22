namespace IndoWildWater.Game.Rendering;

/// <summary>The game's own WGSL. Water, sky and glow come from Three.Net.</summary>
internal static class Shaders
{
    /// <summary>
    /// A shader of this file, ready to compile. <paramref name="lean"/> lights what is not shiny without highlights
    /// or reflections, for graphics chips that are short of time.
    /// </summary>
    public static string For(string source, bool lean) => $"const IWW_LEAN: bool = {(lean ? "true" : "false")};\n" + Matte + source;

    private const string Matte = """
        fn iww_matte(surface: Surface) -> Surface {
            var s = surface;
            if (IWW_LEAN && s.roughness > 0.5) {
                let sky = sample_environment(s.normal, 6.0) * frame.fog_params.w;
                s.emissive += s.albedo * s.occlusion * (sky + frame.ambient.rgb * frame.ambient.w * 0.68);
                // The engine's matte model does not divide by pi, its full one does.
                s.albedo *= 0.3183;
                s.shading_model = SHADING_LAMBERT;
            }
            return s;
        }

        """;

    private const string Noise = """
        fn iww_hash(p: vec3<f32>) -> f32 {
            var q = fract(p * vec3<f32>(0.1031, 0.1030, 0.0973));
            q += dot(q, q.yxz + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        /// Smooth noise, read from NoiseTexture in the occlusion slot: two layers lie side by side in
        /// red and green, so one read gives what would otherwise take eight hashes.
        fn iww_noise(p: vec3<f32>) -> f32 {
            let i = floor(p);
            let f = p - i;
            let w = f * f * (3.0 - 2.0 * f);
            let cell = i.xy + vec2<f32>(37.0, 239.0) * i.z;
            let at = (cell - floor(cell / 256.0) * 256.0 + w.xy + vec2<f32>(0.5)) / 257.0;
            let layers = textureSampleLevel(occlusion_texture, material_sampler, at, 0.0);
            return mix(layers.x, layers.y, w.z);
        }

        """;

    /// <summary>
    /// Everything that uses the shared palette. u is the palette column, 1 - v the baked occlusion.
    /// custom0 = wind, plant (0/1), wing beat, tail beat. custom1 = water level, rain, detail, glow at night.
    /// </summary>
    public const string Prop = PropStart + PropEnd;

    /// <summary>
    /// The same for plants, whose leaves are pictures on cards. Apart because a shader that may cut
    /// pixels away costs every pixel its early depth test. The leaves take the first texture slot, for
    /// the sampler that goes with it, and the palette moves to the emissive one.
    /// </summary>
    public const string Plant = PropStart + """
            let across = context.uv.x * 64.0;
            let code = 1.0 - context.uv.y;
            let entry = vec2<i32>(i32(column), 0);
            s.albedo = textureLoad(emissive_texture, entry, 0).xyz;
            s.roughness = textureLoad(metallic_roughness_texture, entry, 0).y;
            s.metallic = 0.0;
            s.alpha = 1.0;
            s.emissive = vec3<f32>(0.0);
            let step_x = dpdx(vec2<f32>(across / 0.88, -code / 0.92)) * 0.5;
            let step_y = dpdy(vec2<f32>(across / 0.88, -code / 0.92)) * 0.5;
            if (code >= 1.0) {
                let whole = floor(code) - 1.0;
                let level = floor(whole / 4.0);
                let sprite = whole - level * 4.0;
                let at = clamp(vec2<f32>((fract(across) - 0.06) / 0.88, 1.0 - (fract(code) - 0.04) / 0.92), vec2<f32>(0.004), vec2<f32>(0.996));
                let cell = vec2<f32>(sprite - 2.0 * floor(sprite / 2.0), floor(sprite / 2.0));
                // Smaller copies of the picture are blurred, and would lose their leaves one by one.
                let far = max(0.0, log2(max(length(step_x), length(step_y)) * 1024.0));
                var leaf = vec4<f32>(0.0);
                if (IWW_LEAN) {
                    leaf = textureSampleLevel(base_color_texture, material_sampler, (cell + at) * 0.5, far);
                } else {
                    leaf = textureSampleGrad(base_color_texture, material_sampler, (cell + at) * 0.5, step_x, step_y);
                }
                if (leaf.w * (1.0 + far * 0.30) < 0.5) {
                    discard;
                }
                open = (level + 0.5) / 8.0;
                let tint = clamp(s.albedo / vec3<f32>(0.052, 0.150, 0.024), vec3<f32>(0.45), vec3<f32>(1.35));
                s.albedo = mix(vec3<f32>(dot(leaf.xyz, vec3<f32>(0.3, 0.6, 0.1))), leaf.xyz, 0.82) * tint * 0.74;
            }
        """ + PropEnd;

    private const string Motion = Noise + """
        fn user_vertex(context: VertexContext) -> vec3<f32> {
            var p = context.position;
            let column = floor(context.uv.x * 64.0);
            let leaf = select(0.0, 1.0, column >= 5.0 && column <= 8.0);
            let wind = context.custom0.x;
            let t = context.time;
            if (context.custom0.y > 0.5) {
                let gust = sin(t * 0.9 + p.y * 0.12) * 0.6 + sin(t * 2.3 + p.x * 0.4) * 0.4;
                let bend = wind * p.y * p.y * 0.0016;
                let flutter = leaf * wind * 0.055 * sin(t * 4.6 + p.x * 2.1 + p.z * 1.7 + p.y);
                p.x += bend * (0.7 + gust * 0.6) + flutter;
                p.z += bend * 0.35 * gust + flutter * 0.6;
                p.y += flutter * 0.5;
            }
            if (context.custom0.z > 0.0) {
                p.y += sin(t * 2.4 - abs(p.x) * 1.25) * p.x * p.x * 0.17 * context.custom0.z;
            }
            if (context.custom0.w > 0.0) {
                let tail = clamp(0.35 - p.z * 0.55, 0.0, 1.2);
                p.x += sin(t * 6.0 + p.z * 2.2) * 0.14 * tail * tail * context.custom0.w;
            }
            return p;
        }

        """;

    private const string PropStart = Motion + """
        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let column = floor(context.uv.x * 64.0);
            var open = clamp(1.0 - context.uv.y, 0.0, 1.0);

        """;

    /// <summary>
    /// Animals with a hide of their own: the colours, shade included, are a picture. They move like
    /// the props do, and custom0 and custom1 mean the same.
    /// </summary>
    public const string Animal = Motion + """
        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let wet = max(context.custom1.y, 1.0 - smoothstep(0.05, 0.75, context.world_position.y - context.custom1.x));
            let swims = max(context.custom0.z, context.custom0.w);
            // Wet skin shines a little of the sky back, or a leaping shark is a black cut-out.
            s.emissive = s.albedo * 0.10 * swims * clamp(0.6 + context.world_normal.y, 0.0, 1.0);
            s.roughness = mix(0.72, 0.30, max(wet, swims * 0.8));
            s.metallic = 0.0;
            return iww_matte(s);
        }
        """;

    private const string PropEnd = """

            let p = context.world_position;
            let foliage = column >= 5.0 && column <= 8.0;
            s.occlusion = open;
            // A crown is dark inside, but never black: light finds its way down.
            s.albedo *= select(0.56 + 0.44 * open, 0.70 + 0.30 * open, foliage);
            let detail = context.custom1.z;
            if (column >= 11.0 && column <= 17.0) {
                let strata = iww_noise(vec3<f32>(p.x * 0.22, p.y * 1.7, p.z * 0.22));
                var grain = strata;
                if (detail > 0.0) {
                    grain = iww_noise(p * 2.9) * 0.6 + iww_noise(p * 9.0) * 0.4;
                }
                s.albedo *= 0.42 + 0.42 * strata + 0.52 * grain;
                if (column <= 13.0) {
                    let moss = smoothstep(0.40, 0.92, context.world_normal.y + (grain - 0.5) * 1.1);
                    s.albedo = mix(s.albedo, vec3<f32>(0.055, 0.088, 0.022) * (0.6 + 0.8 * grain), moss * 0.75);
                }
            } else if (foliage) {
                s.reflectance = 0.25;
                // Light coming through a leaf from behind.
                let through = pow(clamp(dot(-context.view_direction, frame.sky_sun.xyz), 0.0, 1.0), 3.0);
                s.emissive += s.albedo * through * 0.65 * open;
                s.albedo *= 0.82 + 0.36 * iww_hash(floor(p * 1.4));
            } else if (detail > 0.0 && column < 28.0) {
                s.albedo *= 0.86 + 0.28 * iww_noise(vec3<f32>(p.x * 1.2, p.y * 6.0, p.z * 1.2));
            }
            if (column >= 60.0) {
                // Wet skin shines a little of the sky back, or a leaping dolphin is a black cut-out.
                s.emissive += s.albedo * 0.10 * clamp(0.6 + context.world_normal.y, 0.0, 1.0);
            }
            if (column == 30.0) {
                s.emissive += s.albedo * context.custom1.w;
            }
            if (column == 44.0) {
                s.emissive += s.albedo * (0.6 + context.custom1.w * 1.5);
            }
            let wet = max(context.custom1.y, 1.0 - smoothstep(0.05, 0.75, p.y - context.custom1.x));
            // Skin that lives in the water is its own colour when wet.
            s.albedo *= 1.0 - select(0.38, 0.08, column >= 60.0) * wet * (1.0 - s.metallic);
            // Leaves point every way: a wet one glints, a wet tree does not turn white.
            s.roughness = mix(s.roughness, select(0.22, 0.62, foliage), wet * 0.75);
            return iww_matte(s);
        }
        """;

    /// <summary>
    /// What people wear over their clothes and on their heads, in palette colours like the props. custom1.y = how wet they are.
    /// </summary>
    public const string Gear = """
        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let open = clamp(1.0 - context.uv.y, 0.0, 1.0);
            s.occlusion = open;
            s.albedo *= 0.55 + 0.45 * open;
            s.roughness = mix(s.roughness, 0.24, context.custom1.y * 0.7);
            return iww_matte(s);
        }
        """;

    /// <summary>
    /// People themselves. Two pictures from build_characters.py: how much lighter or darker than its colour a
    /// place is (half = the same), with trim and iris in alpha; and whose colour it is: skin, shirt, shorts,
    /// hair. The colours are the palette, in the emissive slot. custom1.y = how wet they are.
    /// </summary>
    public const string Person = """
        fn iww_color(column: i32) -> vec3<f32> {
            return textureLoad(emissive_texture, vec2<i32>(column, 0), 0).xyz;
        }

        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let paint = textureSample(base_color_texture, material_sampler, context.uv);
            let whose = textureSample(metallic_roughness_texture, material_sampler, context.uv);
            let nobody = clamp(1.0 - dot(whose, vec4<f32>(1.0)), 0.0, 1.0);
            let chosen = iww_color(0) * whose.x + mix(iww_color(6), iww_color(7), paint.w) * whose.y
                + mix(iww_color(8), iww_color(9), paint.w) * whose.z + iww_color(2) * whose.w;
            s.albedo = paint.xyz * (chosen * 2.0 + mix(vec3<f32>(1.0), iww_color(4) * 5.0, paint.w) * nobody);
            let facing = clamp(dot(context.world_normal, context.view_direction), 0.0, 1.0);
            // Skin: a warm edge where light has travelled through it.
            s.emissive = s.albedo * vec3<f32>(0.30, 0.10, 0.05) * pow(1.0 - facing, 3.0) * whose.x;
            s.metallic = 0.0;
            s.occlusion = 1.0;
            // The picture's alpha says trim, not see-through: a window that blends would take it literally.
            s.alpha = 1.0;
            // Eyes are wet in any weather.
            let dry = whose.x * 0.56 + (whose.y + whose.z) * 0.74 + whose.w * 0.50 + nobody * 0.22;
            s.roughness = mix(dry, 0.26, context.custom1.y * (0.45 + 0.25 * (whose.y + whose.z)));
            return iww_matte(s);
        }
        """;

    /// <summary>
    /// Ground and shore. uv.x = height over the nearest water, uv.y = how bare it is (0 grass, 1 rock).
    /// custom0 = grass, detail. custom1 = rock, wetness. custom2 = shore, swash (1) + woods (2). custom3 = path or terrace tint, amount.
    /// </summary>
    public const string Ground = Noise + """
        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let p = context.world_position;
            let broad = iww_noise(p * 0.09);
            let patchy = iww_noise(p * vec3<f32>(0.55, 0.55, 0.55));
            var fine = patchy;
            if (context.custom0.w > 0.0) {
                fine = iww_noise(p * 3.1) * 0.6 + iww_noise(p * 10.0) * 0.4;
            }
            let height = context.uv.x;
            let slope = 1.0 - context.world_normal.y;

            var grass = context.custom0.xyz * (0.30 + 0.62 * broad + 0.62 * fine);
            grass = mix(grass, context.custom3.xyz * (0.7 + 0.5 * fine), context.custom3.w * smoothstep(0.35, 0.7, patchy));
            let strata = iww_noise(vec3<f32>(p.x * 0.16, p.y * 1.3, p.z * 0.16));
            let rock = context.custom1.xyz * (0.45 + 0.7 * strata + 0.4 * fine);
            let shore = context.custom2.xyz * (0.8 + 0.3 * fine);

            let bare = smoothstep(0.30, 0.62, slope * 1.25 + context.uv.y * 0.75 + (fine - 0.5) * 0.35);
            var color = mix(grass, rock, bare);
            let beach = (1.0 - smoothstep(0.5, 1.7, height + (patchy - 0.5) * 1.3)) * (1.0 - bare * 0.7);
            color = mix(color, shore, beach);

            let line = 1.0 - smoothstep(0.02, 0.55, height + (fine - 0.5) * 0.2);
            let wet = max(line, context.custom1.w);
            color *= 1.0 - 0.45 * wet;
            s.roughness = mix(0.95, 0.28, wet * 0.8);

            // Hills too far to plant wear a canopy instead: crowns, lit from above, dark between.
            if (context.custom2.w > 1.5) {
                let crowns = iww_noise(p * vec3<f32>(0.19, 0.10, 0.19)) * 0.62 + iww_noise(p * 0.52) * 0.38;
                let wooded = smoothstep(5.0, 13.0, height + (broad - 0.5) * 9.0) * (1.0 - bare * 0.85);
                let leaves = mix(vec3<f32>(0.010, 0.026, 0.008), context.custom0.xyz * vec3<f32>(1.05, 1.15, 0.9), smoothstep(0.28, 0.74, crowns));
                color = mix(color, leaves, wooded);
                let far = clamp(1.0 - length(frame.camera_position.xyz - p) / 700.0, 0.0, 1.0);
                s.normal = normalize(s.normal + vec3<f32>(iww_noise(p * 0.31 + 7.0) - 0.5, 0.0, iww_noise(p * 0.31 + 31.0) - 0.5) * 1.9 * wooded * far);
            }

            if (fract(context.custom2.w * 0.5) > 0.25) {
                // The last of each wave runs up the sand and drains away.
                let run = 0.30 + 0.34 * sin(context.time * 0.55 + p.x * 0.035 + broad * 5.0);
                let edge = height - run;
                let lace = smoothstep(0.35, 0.75, iww_noise(vec3<f32>(p.x * 1.4, context.time * 0.35, p.z * 1.4)) + smoothstep(0.35, 0.0, abs(edge)) * 0.5);
                let foam = (1.0 - smoothstep(0.0, 0.10, edge)) * lace;
                color = mix(color, vec3<f32>(0.86, 0.91, 0.92), clamp(foam, 0.0, 1.0));
            }

            s.albedo = color;
            s.occlusion = 0.75 + 0.25 * fine;
            return iww_matte(s);
        }
        """;

    /// <summary>
    /// Spray, foam flecks, mist and splashes in one draw call. uv.x carries age (0..255) and the corner,
    /// uv.y the kind and a random byte. custom0 = lit colour, custom1 = shade colour.
    /// </summary>
    public const string Spray = """
        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            let corner = (fract(context.uv) - vec2<f32>(0.25)) * 2.0;
            let age = floor(context.uv.x) / 255.0;
            let packed = floor(context.uv.y);
            let kind = floor(packed / 256.0);
            let seed = (packed - kind * 256.0) / 255.0;
            let r = length(corner - vec2<f32>(0.5)) * 2.0;
            let fade = clamp((1.0 - age) * 1.6, 0.0, 1.0) * smoothstep(0.0, 0.05, age + 0.02);
            var alpha = 0.0;
            var color = context.custom0.xyz;
            if (kind < 0.5) {
                // A drop.
                alpha = smoothstep(1.0, 0.35, r) * 0.95;
                color *= 0.85 + 0.3 * seed;
            } else if (kind < 2.5 || kind > 3.5) {
                // A splash from the sheet: bursts in the upper rows, fans in the third, mist in the last.
                let sheet = kind < 1.5;
                let mist = kind > 1.5 && kind < 2.5;
                let pick = floor(seed * 7.99);
                let row = select(select(2.0, 3.0, mist), floor(pick / 4.0), sheet);
                let cell = vec2<f32>(pick - floor(pick / 4.0) * 4.0, row);
                let at = (cell + vec2<f32>(corner.x, 1.0 - corner.y)) * 0.25;
                let shape = textureSampleGrad(base_color_texture, material_sampler, at, dpdx(context.uv) * vec2<f32>(0.5, -0.5), dpdy(context.uv) * vec2<f32>(0.5, -0.5)).x;
                // It thins from the edges as it ages, the way water tears.
                alpha = select(smoothstep(age * 0.45, age * 0.45 + 0.60, shape) * 0.92, shape * 0.50, mist);
                color = mix(context.custom1.xyz * 0.82, color * 0.94, clamp(shape * shape * 1.25 + corner.y * 0.25 - 0.10, 0.0, 1.0));
            } else {
                // Confetti and sparks: a hue per piece.
                let hue = seed * 6.2831853;
                color = vec3<f32>(0.55) + vec3<f32>(0.5, 0.42, 0.45) * cos(vec3<f32>(0.0, 2.1, 4.2) + hue);
                alpha = step(r, 0.72);
            }
            s.albedo = vec3<f32>(0.0);
            s.emissive = color;
            s.alpha = alpha * fade;
            s.shading_model = SHADING_BASIC;
            return s;
        }
        """;

    /// <summary>
    /// Rain, or fireflies, in a box that follows the camera; the CPU never touches a vertex.
    /// normal = cell of the streak, uv = corner and a random number. custom0 = fall x, y, z and streak length.
    /// custom1 = colour, opacity. custom2 = box half size, box height, kind (0 rain, 1 fireflies), width.
    /// </summary>
    public const string Rain = """
        fn user_vertex(context: VertexContext) -> vec3<f32> {
            let half_size = context.custom2.x;
            let tall = context.custom2.y;
            let eye = frame.camera_position.xyz;
            let fall = context.custom0.xyz;
            var home = context.position * vec3<f32>(half_size * 2.0, tall, half_size * 2.0);
            home += fall * context.time;
            let low = eye - vec3<f32>(half_size, tall * 0.45, half_size);
            let size = vec3<f32>(half_size * 2.0, tall, half_size * 2.0);
            var at = low + (fract((home - low) / size)) * size;
            let corner = context.uv.x;
            if (context.custom2.z > 0.5) {
                at += vec3<f32>(sin(context.time * 0.7 + context.position.x * 40.0), sin(context.time * 0.9 + context.position.y * 50.0) * 0.6, cos(context.time * 0.6 + context.position.z * 45.0)) * 0.9;
            }
            let toward = normalize(eye - at);
            var along = normalize(fall + vec3<f32>(0.0, -0.001, 0.0));
            if (context.custom2.z > 0.5) {
                along = vec3<f32>(0.0, 1.0, 0.0);
            }
            let side = normalize(cross(along, toward));
            let sx = select(-1.0, 1.0, corner == 1.0 || corner == 2.0);
            let sy = select(0.0, 1.0, corner >= 2.0);
            // A drop right in front of the lens is a blur nobody sees, not a white bar across the picture.
            let away = length(eye - at);
            let shown = select(smoothstep(2.2, 5.0, away), 1.0, context.custom2.z > 0.5);
            return at + side * sx * context.custom2.w * shown + along * sy * context.custom0.w * shown;
        }

        fn user_surface(context: SurfaceContext, surface: Surface) -> Surface {
            var s = surface;
            s.albedo = vec3<f32>(0.0);
            s.emissive = context.custom1.xyz;
            var alpha = context.custom1.w;
            if (context.custom2.z > 0.5) {
                alpha *= smoothstep(0.55, 1.0, sin(context.time * 1.7 + context.uv.y * 60.0));
            }
            s.alpha = alpha;
            s.shading_model = SHADING_BASIC;
            return s;
        }
        """;
}
