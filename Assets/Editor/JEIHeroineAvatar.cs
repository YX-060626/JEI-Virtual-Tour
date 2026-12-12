using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class JEIStructureBlockout
{
    const string HeroineName = "Tour Avatar__articulated_heroine";
    const string HeroineFolder = CharacterFolder + "/Heroine";

    static readonly Vector4[] HeroineHeadProfile =
    {
        new Vector4(-.157f, .034f, .032f, .043f), new Vector4(-.144f, .070f, .061f, .030f),
        new Vector4(-.121f, .092f, .084f, .018f), new Vector4(-.093f, .106f, .098f, .009f),
        new Vector4(-.059f, .114f, .109f, .003f), new Vector4(-.020f, .121f, .115f, -.001f),
        new Vector4(.026f, .123f, .117f, -.006f), new Vector4(.070f, .123f, .120f, -.008f),
        new Vector4(.110f, .118f, .118f, -.011f), new Vector4(.146f, .101f, .103f, -.016f),
        new Vector4(.171f, .074f, .076f, -.020f), new Vector4(.189f, .042f, .040f, -.022f),
        new Vector4(.196f, .010f, .011f, -.023f)
    };

    static readonly Vector4[] HeroineJacketProfile =
    {
        new Vector4(.008f, .159f, .106f, 0), new Vector4(.040f, .163f, .111f, 0),
        new Vector4(.109f, .146f, .102f, 0), new Vector4(.186f, .145f, .102f, .003f),
        new Vector4(.268f, .169f, .121f, .007f), new Vector4(.345f, .185f, .117f, .004f),
        new Vector4(.391f, .191f, .105f, 0), new Vector4(.425f, .154f, .089f, 0),
        new Vector4(.462f, .086f, .071f, .002f)
    };

    sealed class HeroinePalette
    {
        public readonly Material skin = HeroineMaterial("Refined_Warm_Skin", new Color(.88f, .66f, .56f));
        public readonly Material lips = HeroineMaterial("Portrait_Lip_Line", new Color(.37f, .195f, .16f));
        public readonly Material lowerLip = HeroineMaterial("Portrait_Lower_Lip", new Color(.63f, .38f, .30f));
        public readonly Material hair = HeroineMaterial("Portrait_Dark_Brown_Hair", new Color(.125f, .088f, .070f), .20f);
        public readonly Material brow = HeroineMaterial("Portrait_Dark_Brows", new Color(.194f, .119f, .092f));
        public readonly Material iris = HeroineMaterial("Portrait_Brown_Iris", new Color(.30f, .225f, .157f), .25f);
        public readonly Material ink = HeroineMaterial("Refined_Eye_Contour", new Color(.09f, .054f, .050f));
        public readonly Material ivory = HeroineMaterial("Refined_Ivory_Jersey", new Color(.95f, .91f, .80f));
        public readonly Material whites = HeroineMaterial("Refined_Eye_White", new Color(.95f, .92f, .87f), .26f);
        public readonly Material jacket = HeroineMaterial("Refined_Deep_Teal_Twill", new Color(.20f, .43f, .40f));
        public readonly Material trim = HeroineMaterial("Refined_Teal_Seams", new Color(.115f, .28f, .25f));
        public readonly Material lapel = HeroineMaterial("Refined_Teal_Lapels", new Color(.26f, .49f, .44f));
        public readonly Material brass = HeroineMaterial("Refined_Brass_Accents", new Color(.86f, .67f, .37f), .38f);
        public readonly Material trousers = HeroineMaterial("Refined_Indigo_Denim", new Color(.22f, .29f, .40f));
        public readonly Material boot = HeroineMaterial("Refined_Cognac_Boots", new Color(.52f, .28f, .18f), .22f);
        public readonly Material sole = HeroineMaterial("Refined_Boot_Outsole", new Color(.27f, .15f, .105f));
    }

    static void BuildHeroineAvatar(JEIStructureView view)
    {
        if (!view || !view.walkPlayer) throw new InvalidOperationException("The tour player is missing.");
        var tour = view.walkPlayer.GetComponent<JEITourController>();
        if (!tour) throw new InvalidOperationException("The tour player has no walking controller.");
        if (!AssetDatabase.IsValidFolder(CharacterFolder)) AssetDatabase.CreateFolder("Assets", "JEI_Character");
        if (!AssetDatabase.IsValidFolder(HeroineFolder)) AssetDatabase.CreateFolder(CharacterFolder, "Heroine");

        var palette = new HeroinePalette();
        var avatar = Group(tour.transform, HeroineName);
        avatar.gameObject.AddComponent<JEIGeneratedObject>();
        try
        {
            var motion = avatar.gameObject.AddComponent<JEIAvatarMotion>();
            motion.hips = Joint(avatar, "Hips", new Vector3(0, .94f, 0));
            motion.chest = Joint(motion.hips, "Chest", Vector3.zero);
            HeroineMesh(motion.hips, "High waist denim", "Refined_Pelvis", palette.trousers, HeroineProfileMesh(new[]
            {
                new Vector4(-.075f, .080f, .070f, 0), new Vector4(-.048f, .135f, .090f, 0),
                new Vector4(-.010f, .164f, .106f, 0), new Vector4(.051f, .150f, .102f, 0)
            }));
            BuildRefinedJacket(motion.chest, palette);
            motion.head = Joint(motion.chest, "Head", new Vector3(0, .628f, .007f));
            motion.head.localScale = new Vector3(.94f, .96f, .96f);
            BuildRefinedFace(motion.head, palette);
            BuildRefinedHair(motion.head, palette);
            BuildPortraitGlasses(motion.head);
            BuildRefinedLimbs(motion, -1, palette);
            BuildRefinedLimbs(motion, 1, palette);
            motion.Animate(Vector3.zero, false, true, 0, 1);
        }
        catch
        {
            Object.DestroyImmediate(avatar.gameObject);
            throw;
        }

        var old = tour.avatar;
        tour.avatar = avatar;
        if (old && old.name == HeroineName && old.GetComponent<JEIGeneratedObject>())
            Object.DestroyImmediate(old.gameObject);
        else if (old)
            old.gameObject.SetActive(false);
    }

    static void BuildRefinedJacket(Transform chest, HeroinePalette p)
    {
        var jacket = HeroineMesh(chest, "Tailored teal jacket", "Refined_Jacket", p.jacket, HeroineJacketMesh());
        jacket.sharedMaterials = new[] { p.jacket, p.lapel, p.ivory };
        HeroineMesh(chest, "Neck", "Refined_Neck", p.skin, HeroineProfileMesh(new[]
        {
            new Vector4(.429f, .063f, .060f, .001f), new Vector4(.473f, .053f, .053f, .003f),
            new Vector4(.533f, .048f, .054f, .013f), new Vector4(.562f, .064f, .058f, .011f)
        }));

        foreach (int side in new[] { -1, 1 })
        {
            float y = .122f;
            float x = side * .110f;
            HeroinePoint(chest, "Waist pocket welt", new Vector3(x, y, HeroineSurfaceDepth(HeroineJacketProfile, x, y) - .002f),
                new Vector3(.061f, .010f, .012f), p.trim, new Vector3(0, side * 32f, side * 19f));
        }
        const float pinX = -.118f;
        const float pinY = .305f;
        HeroinePoint(chest, "Campus enamel pin", new Vector3(pinX, pinY, HeroineSurfaceDepth(HeroineJacketProfile, pinX, pinY) + .001f),
            new Vector3(.022f, .022f, .011f), p.brass, new Vector3(0, -30f, 0));
    }

    static Mesh HeroineJacketMesh()
    {
        // The jacket, lapels and shirt share one surface and one set of normals.
        int[] columns = { 18, 4, 10, 4, 18 };
        int[] materialIndices = { 0, 1, 2, 1, 0 };
        int stride = 0;
        foreach (int count in columns) stride += count;
        int rows = (HeroineJacketProfile.Length - 1) * 5;
        var vertices = new List<Vector3>();
        var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };

        for (int row = 0; row <= rows; row++)
        {
            int lower = Mathf.Min(row / 5, HeroineJacketProfile.Length - 2);
            Vector4 section = Vector4.Lerp(HeroineJacketProfile[lower], HeroineJacketProfile[lower + 1], (row - lower * 5) / 5f);
            float opening = Mathf.SmoothStep(.042f, .068f, Mathf.InverseLerp(.047f, .410f, section.x));
            float lapel = Mathf.SmoothStep(.011f, .022f, Mathf.InverseLerp(.120f, .370f, section.x));
            float innerAngle = Mathf.Asin(Mathf.Min(opening / section.y, .83f));
            float outerAngle = Mathf.Asin(Mathf.Min((opening + lapel) / section.y, .96f));
            float[] edges = { -Mathf.PI, -outerAngle, -innerAngle, innerAngle, outerAngle, Mathf.PI };
            int columnOffset = 0;
            for (int panel = 0; panel < columns.Length; panel++)
            {
                var faces = triangles[materialIndices[panel]];
                for (int column = 0; column < columns[panel]; column++)
                {
                    float angle = Mathf.Lerp(edges[panel], edges[panel + 1], column / (float)columns[panel]);
                    vertices.Add(new Vector3(section.y * Mathf.Sin(angle), section.x, section.w + section.z * Mathf.Cos(angle)));
                    if (row == rows) continue;
                    int a = row * stride + columnOffset + column;
                    int b = row * stride + (columnOffset + column + 1) % stride;
                    faces.AddRange(new[] { a, b, a + stride, b, b + stride, a + stride });
                }
                columnOffset += columns[panel];
            }
        }

        int bottom = vertices.Count;
        vertices.Add(new Vector3(0, HeroineJacketProfile[0].x, HeroineJacketProfile[0].w));
        Vector4 last = HeroineJacketProfile[HeroineJacketProfile.Length - 1];
        int top = vertices.Count;
        vertices.Add(new Vector3(0, last.x, last.w));
        for (int column = 0; column < stride; column++)
        {
            int next = (column + 1) % stride;
            triangles[0].AddRange(new[] { bottom, next, column, top, rows * stride + column, rows * stride + next });
        }

        var mesh = new Mesh { subMeshCount = triangles.Length };
        mesh.SetVertices(vertices);
        for (int index = 0; index < triangles.Length; index++) mesh.SetTriangles(triangles[index], index);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void BuildRefinedFace(Transform head, HeroinePalette p)
    {
        Material face = HeroineMaterial("Portrait_Face_With_Stubble", p.skin.color);
        face.mainTexture = BuildPortraitStubbleTexture();
        EditorUtility.SetDirty(face);
        HeroineMesh(head, "Portrait face with jaw stubble", "Refined_Face", face,
            HeroineProfileMesh(HeroineHeadProfile, HeroineFaceRelief));

        Material earShade = HeroineMaterial("Portrait_Ear_Shade", new Color(.66f, .415f, .34f));
        foreach (int side in new[] { -1, 1 })
        {
            var ear = Joint(head, "Ear", new Vector3(side * .119f, -.032f, -.011f));
            ear.localRotation = Quaternion.Euler(0, side * 19f, side * -12f);
            HeroinePoint(ear, "Outer ear", Vector3.zero, new Vector3(.042f, .079f, .038f), p.skin);
            HeroinePoint(ear, "Ear concha", new Vector3(side * .005f, .004f, .016f),
                new Vector3(.021f, .044f, .009f), earShade);
            HeroinePoint(ear, "Ear tragus", new Vector3(-side * .006f, -.006f, .016f),
                new Vector3(.014f, .022f, .012f), p.skin);
            BuildRefinedEye(head, side, p);
        }

        var mouth = new List<Vector3>();
        var lowerLip = new List<Vector3>();
        for (int index = 0; index <= 24; index++)
        {
            float t = index / 12f - 1f;
            float x = t * .036f;
            float y = -.087f + .0025f * t - .003f * t * t + .0026f * Mathf.Exp(-t * t * 15f);
            mouth.Add(new Vector3(x, y, HeroineFaceDepth(x, y) + .0014f));
            x *= .87f;
            y -= .0038f;
            lowerLip.Add(new Vector3(x, y, HeroineFaceDepth(x, y) + .0013f));
        }
        HeroineLock(head, "Closed mouth", "Refined_Smile", p.lips, mouth, .0019f, .0015f);
        HeroineLock(head, "Lower lip", "Refined_Lower_Lip", p.lowerLip, lowerLip, .0027f, .0017f);
    }

    static Texture2D BuildPortraitStubbleTexture()
    {
        const int size = 512;
        var pixels = new Color32[size * size];
        var hairDensity = new float[pixels.Length];
        float chinY = HeroineHeadProfile[0].x;
        float crownY = HeroineHeadProfile[HeroineHeadProfile.Length - 1].x;
        var stubble = new Color(.43f, .43f, .42f);
        var warmSkin = new Color(1f, .91f, .87f);
        for (int row = 0; row < size; row++)
        {
            float y = Mathf.Lerp(chinY, crownY, (row + .5f) / size);
            Vector4 section = HeroineProfileAt(HeroineHeadProfile, y);
            for (int column = 0; column < size; column++)
            {
                float angle = ((column + .5f) / size - .5f) * 2f * Mathf.PI;
                float front = Mathf.Cos(angle);
                float side = Mathf.Abs(Mathf.Sin(angle));
                float x = side * section.y;

                // The strongest stubble sits on the chin and follows the jaw toward each ear.
                float jawTop = Mathf.Lerp(-.116f, -.082f, Mathf.SmoothStep(0f, 1f, side));
                float jawFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(jawTop - .020f, jawTop + .020f, y));
                float jaw = jawFade * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.26f, .28f, front));
                float chin = Mathf.Exp(-Mathf.Pow(x / .054f, 2f) - Mathf.Pow((y + .130f) / .023f, 2f));
                float whiskerLine = -.069f - .35f * x;
                float upperLip = Mathf.Exp(-Mathf.Pow((y - whiskerLine) / .0070f, 2f))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.041f, .020f, x)) * Mathf.Clamp01(front);
                float sideburn = Mathf.Exp(-Mathf.Pow((front - .23f) / .21f, 2f) - Mathf.Pow((y + .041f) / .039f, 2f));
                float speckle = Mathf.PerlinNoise(column * .67f, row * .87f);
                float beard = Mathf.Max(jaw * .44f, Mathf.Max(chin * .64f, Mathf.Max(upperLip * .46f, sideburn * .34f)));
                hairDensity[row * size + column] = beard;
                beard *= Mathf.Lerp(.77f, 1.22f, speckle);

                float cheek = Mathf.Exp(-Mathf.Pow((x - .087f) / .032f, 2f) - Mathf.Pow((y + .032f) / .036f, 2f))
                    * Mathf.Clamp01(front) * .55f;
                Color tint = Color.Lerp(Color.white, warmSkin, cheek);
                pixels[row * size + column] = Color.Lerp(tint, stubble, Mathf.Clamp01(beard));
            }
        }

        DrawPortraitWhiskers(pixels, hairDensity, size, chinY, crownY);

        const string textureName = "Portrait_Jaw_Stubble";
        string path = HeroineFolder + "/" + textureName + ".asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool created = !texture;
        if (created)
            texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = textureName };
        texture.wrapModeU = TextureWrapMode.Repeat;
        texture.wrapModeV = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Trilinear;
        texture.SetPixels32(pixels);
        texture.Apply();
        if (created) AssetDatabase.CreateAsset(texture, path);
        else EditorUtility.SetDirty(texture);
        return texture;
    }

    static void DrawPortraitWhiskers(Color32[] pixels, float[] density, int size, float chinY, float crownY)
    {
        const int spacing = 4;
        var random = new System.Random(4729);
        float Sample() => (float)random.NextDouble();

        for (int row = 4; row < size - spacing; row += spacing)
            for (int column = 0; column < size - spacing; column += spacing)
            {
                // Jitter the roots and thin the distribution where the beard fades into the cheek.
                var root = new Vector2(column + Sample() * spacing, row + Sample() * spacing);
                float strength = Mathf.InverseLerp(.08f, .53f, density[(int)root.y * size + (int)root.x]);
                if (Sample() >= strength * .87f) continue;

                float y = Mathf.Lerp(chinY, crownY, root.y / size);
                float across = root.x / size - .5f;
                float towardChin = -Mathf.Clamp(across * 6f, -.92f, .92f);
                float upperLip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.092f, -.071f, y))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.10f, .041f, Mathf.Abs(across)));
                float sweep = Mathf.Lerp(towardChin, -towardChin * .8f, upperLip) + (Sample() - .5f) * .60f;
                float length = Mathf.Lerp(1.8f, 4.4f, Sample()) * Mathf.Lerp(1f, .75f, upperLip);
                Vector2 strand = new Vector2(sweep, -1f).normalized * length;
                Vector2 tip = root + strand;
                float width = Mathf.Lerp(.48f, .66f, Sample());
                float opacity = Mathf.Lerp(.43f, .82f, strength) * Mathf.Lerp(.76f, 1f, Sample());
                Color tint = Color.Lerp(new Color(.17f, .14f, .13f), new Color(.34f, .30f, .27f), Sample());

                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(root.x, tip.x) - 1f));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(root.x, tip.x) + 1f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(tip.y - 1f));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(root.y + 1f));
                for (int pixelY = minY; pixelY <= maxY; pixelY++)
                    for (int pixelX = minX; pixelX <= maxX; pixelX++)
                    {
                        var sample = new Vector2(pixelX + .5f, pixelY + .5f);
                        float along = Mathf.Clamp01(Vector2.Dot(sample - root, strand) / strand.sqrMagnitude);
                        float distance = Vector2.Distance(sample, root + strand * along);
                        float coverage = Mathf.Clamp01(.5f + width * (1f - .70f * along) - distance);
                        int index = pixelY * size + pixelX;
                        pixels[index] = Color.Lerp(pixels[index], tint, coverage * opacity * (1f - .68f * along));
                    }
            }
    }

    static float HeroineFaceRelief(float x, float y)
    {
        float absX = Mathf.Abs(x);
        float bridge = Mathf.Exp(-Mathf.Pow(x / .019f, 2f) - Mathf.Pow((y - .006f) / .052f, 2f));
        float tip = Mathf.Exp(-Mathf.Pow(x / .026f, 2f) - Mathf.Pow((y + .039f) / .019f, 2f));
        float wings = Mathf.Exp(-Mathf.Pow((absX - .020f) / .011f, 2f) - Mathf.Pow((y + .048f) / .013f, 2f));
        float brow = Mathf.Exp(-Mathf.Pow((absX - .053f) / .037f, 2f) - Mathf.Pow((y - .053f) / .016f, 2f));
        float socket = Mathf.Exp(-Mathf.Pow((absX - .052f) / .030f, 2f) - Mathf.Pow((y - .018f) / .017f, 2f));
        float cheek = Mathf.Exp(-Mathf.Pow((absX - .073f) / .033f, 2f) - Mathf.Pow((y + .030f) / .033f, 2f));
        float chin = Mathf.Exp(-Mathf.Pow(x / .057f, 2f) - Mathf.Pow((y + .125f) / .021f, 2f));
        return .018f * bridge + .029f * tip + .008f * wings + .009f * brow - .004f * socket
            + .006f * cheek + .009f * chin;
    }

    static float HeroineFaceDepth(float x, float y)
    {
        Vector4 section = HeroineProfileAt(HeroineHeadProfile, y);
        float across = Mathf.Clamp(x / section.y, -1f, 1f);
        float front = Mathf.Sqrt(1f - across * across);
        return section.w + (section.z + HeroineFaceRelief(x, y)) * front;
    }

    static void BuildRefinedEye(Transform head, int side, HeroinePalette p)
    {
        const float center = .052f;
        const float width = .028f;
        const float upper = .012f;
        const float lower = .009f;
        const int segments = 32;
        float Midline(float x) => .019f + (x * side - center) * .055f;
        Vector3 EyeDepth(float x, float y)
        {
            float dx = (x * side - center) / width;
            float height = y - Midline(x);
            float dy = height / (height >= 0 ? upper : lower);
            float bulge = .0028f + .0045f * (1f - dx * dx - dy * dy);
            return new Vector3(x, y, HeroineFaceDepth(x, y) + bulge);
        }

        Vector2 EyeRim(float angle)
        {
            float x = side * center + Mathf.Cos(angle) * width;
            float sine = Mathf.Sin(angle);
            return new Vector2(x, Midline(x) + sine * (sine >= 0 ? upper : lower));
        }

        // The white, iris and pupil share the same curved mesh.
        float irisX = side * (center - .002f);
        var irisCenter = new Vector2(irisX, Midline(irisX) + .0015f);
        const float irisRadius = .0091f;
        var vertices = new List<Vector3> { EyeDepth(irisCenter.x, irisCenter.y) };
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
        int[] ringMaterials = { 0, 1, 0, 2, 2 };
        for (int ring = 0; ring < ringMaterials.Length; ring++)
        {
            var triangles = faces[ringMaterials[ring]];
            for (int index = 0; index < segments; index++)
            {
                float angle = index * Mathf.PI * 2f / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 iris = irisCenter + direction * irisRadius;
                Vector2 edge = EyeRim(angle);
                Vector2 point = ring switch
                {
                    0 => irisCenter + direction * .0045f,
                    1 => irisCenter + direction * .0082f,
                    2 => iris,
                    3 => Vector2.Lerp(iris, edge, .5f),
                    _ => edge
                };
                vertices.Add(EyeDepth(point.x, point.y));
                int next = (index + 1) % segments;
                if (ring == 0)
                    triangles.AddRange(new[] { 0, 1 + index, 1 + next });
                else
                {
                    int inner = 1 + (ring - 1) * segments;
                    int outer = inner + segments;
                    triangles.AddRange(new[] { inner + index, outer + index, inner + next,
                        inner + next, outer + index, outer + next });
                }
            }
        }
        var eye = new Mesh { subMeshCount = faces.Length };
        eye.SetVertices(vertices);
        for (int index = 0; index < faces.Length; index++) eye.SetTriangles(faces[index], index);
        eye.RecalculateNormals();
        eye.RecalculateBounds();
        var eyeRenderer = HeroineMesh(head, "Brown eye", "Refined_Eye_" + side, p.ink, eye);
        eyeRenderer.sharedMaterials = new[] { p.ink, p.iris, p.whites };

        Vector3 glint = EyeDepth(irisCenter.x - .0025f, irisCenter.y + .0034f);
        HeroinePoint(head, "Catchlight", glint + Vector3.forward * .0011f,
            new Vector3(.0036f, .0036f, .0025f), p.whites);

        var eyeLine = new List<Vector3>();
        var browLine = new List<Vector3>();
        for (int index = 0; index <= 18; index++)
        {
            float t = index / 18f;
            Vector2 rim = EyeRim(t * Mathf.PI);
            eyeLine.Add(EyeDepth(rim.x, rim.y) + Vector3.forward * .0005f);
            float x = side * Mathf.Lerp(.023f, .096f, t);
            float y = .053f + Mathf.Sin(t * Mathf.PI * .91f) * .009f - t * .002f;
            browLine.Add(new Vector3(x, y, HeroineFaceDepth(x, y) + .0018f));
        }
        HeroineLock(head, "Upper eyelid contour", "Refined_Lid_" + side, p.ink, eyeLine, .0017f, .0016f);
        HeroineLock(head, "Tapered eyebrow", "Refined_Brow_" + side, p.brow, browLine, .0049f, .0023f);
    }

    static void BuildRefinedHair(Transform head, HeroinePalette p)
    {
        const int segments = 100;
        const int rings = 34;
        const float crown = .212f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int ring = 0; ring <= rings; ring++)
        {
            float t = ring / (float)rings;
            for (int index = 0; index < segments; index++)
            {
                float angle = index * Mathf.PI * 2f / segments;
                float forward = Mathf.Cos(angle);
                float sideways = Mathf.Sin(angle);
                float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.40f, .79f, forward));
                float temple = .017f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(sideways) - .585f) / .19f, 2f));
                float fringe = .128f + temple + .003f * Mathf.Sin(angle * 10f - .5f) - .003f * sideways;
                float aboveEar = .065f * Mathf.Exp(-Mathf.Pow((forward + .025f) / .36f, 2f));
                float sideburn = .045f * Mathf.Exp(-Mathf.Pow((forward - .37f) / .12f, 2f));
                float side = Mathf.Lerp(-.078f, .020f, Mathf.InverseLerp(-1f, .42f, forward)) + aboveEar - sideburn;
                float hairline = Mathf.Lerp(side, fringe, front);
                float y = Mathf.Lerp(crown, hairline, 1f - Mathf.Cos(t * Mathf.PI * .5f));

                Vector4 section = HeroineProfileAt(HeroineHeadProfile, y);
                float dome = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Max(0f, y - .042f) / (crown - .042f), 2f)));
                float scalp = Mathf.InverseLerp(crown, .183f, y);
                float curls = Mathf.PerlinNoise(9f + sideways * 7f + 6f * t, 9f + forward * 7f + 4f * t);
                float fineCurls = Mathf.PerlinNoise(17f + sideways * 19f + 5f * t, 5f + forward * 19f + 3f * t);
                float relief = ((curls - .35f) * .0095f + (fineCurls - .5f) * .003f) * dome;
                float width = Mathf.Max(.001f, Mathf.Max(.136f * dome, (section.y + .0065f) * scalp) + relief);
                float depth = Mathf.Max(.001f, Mathf.Max(.139f * dome, (section.z + .0075f) * scalp) + relief);
                vertices.Add(new Vector3(width * sideways, y, section.w + depth * forward));
            }
        }

        for (int index = 0; index < segments; index++)
        {
            Vector3 edge = vertices[rings * segments + index];
            vertices.Add(new Vector3(edge.x * .87f, edge.y + .002f, -.013f + (edge.z + .013f) * .87f));
        }
        for (int ring = 0; ring <= rings; ring++)
            for (int index = 0; index < segments; index++)
            {
                int a = ring * segments + index;
                int b = ring * segments + (index + 1) % segments;
                triangles.AddRange(new[] { a, a + segments, b, b, a + segments, b + segments });
            }

        int top = vertices.Count;
        vertices.Add(new Vector3(0, crown, -.023f));
        for (int index = 0; index < segments; index++)
            triangles.AddRange(new[] { top, index, (index + 1) % segments });
        HeroineMesh(head, "Short textured hair", "Refined_Hair_Cap", p.hair, HeroineNewMesh(vertices, triangles));
    }

    static void BuildPortraitGlasses(Transform head)
    {
        Material frame = HeroineMaterial("Portrait_Charcoal_Frames", new Color(.090f, .086f, .083f), .30f);
        var points = new List<Vector3>();
        var triangles = new List<int>();
        var lensVertices = new List<Vector3>();
        var lensTriangles = new List<int>();
        const int segments = 48;

        float FaceFrameDepth(float x) => .148f - .039f * Mathf.Pow(Mathf.Abs(x) / .108f, 2f);
        foreach (int side in new[] { -1, 1 })
        {
            var outline = new Vector3[segments];
            for (int index = 0; index < outline.Length; index++)
            {
                float angle = index * Mathf.PI * 2f / outline.Length;
                float cosine = Mathf.Cos(angle);
                float sine = Mathf.Sin(angle);
                float x = side * (.061f + Mathf.Sign(cosine) * Mathf.Pow(Mathf.Abs(cosine), .48f) * .044f);
                float y = .020f + Mathf.Sign(sine) * Mathf.Pow(Mathf.Abs(sine), .57f) * (sine >= 0 ? .024f : .026f);
                y += .15f * (Mathf.Abs(x) - .061f);
                outline[index] = new Vector3(x, y, FaceFrameDepth(x));
            }
            AppendPortraitFrame(points, triangles, outline, .0023f, true, Vector3.forward);
            int lensCenter = lensVertices.Count;
            lensVertices.Add(new Vector3(side * .061f, .020f, FaceFrameDepth(.061f) - .001f));
            for (int index = 0; index < outline.Length; index++)
            {
                lensVertices.Add(outline[index] - Vector3.forward * .001f);
                int first = lensCenter + 1 + index;
                int next = lensCenter + 1 + (index + 1) % outline.Length;
                lensTriangles.AddRange(side > 0 ? new[] { lensCenter, first, next } : new[] { lensCenter, next, first });
            }

            var temple = new[]
            {
                new Vector3(side * .105f, .029f, FaceFrameDepth(.105f)),
                new Vector3(side * .120f, .027f, .084f),
                new Vector3(side * .130f, .021f, .032f),
                new Vector3(side * .133f, .010f, -.022f),
                new Vector3(side * .130f, -.020f, -.045f)
            };
            AppendPortraitFrame(points, triangles, temple, .0020f, false, Vector3.up);
        }

        var bridge = new[]
        {
            new Vector3(-.018f, .027f, FaceFrameDepth(.018f)),
            new Vector3(-.009f, .029f, .148f),
            new Vector3(0, .030f, .149f),
            new Vector3(.009f, .029f, .148f),
            new Vector3(.018f, .027f, FaceFrameDepth(.018f))
        };
        AppendPortraitFrame(points, triangles, bridge, .00215f, false, Vector3.forward);
        HeroineMesh(head, "Thin rectangular glasses", "Portrait_Rectangular_Glasses", frame, HeroineNewMesh(points, triangles));

        Material glass = HeroineMaterial("Portrait_Clear_Lenses", new Color(.81f, .89f, .96f, .07f), .55f);
        glass.SetFloat("_Surface", 1f);
        glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0f);
        glass.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(glass);
        var lensRenderer = HeroineMesh(head, "Clear lenses", "Portrait_Glasses_Lenses", glass, HeroineNewMesh(lensVertices, lensTriangles));
        lensRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lensRenderer.receiveShadows = false;
    }

    static void AppendPortraitFrame(List<Vector3> vertices, List<int> triangles, Vector3[] path, float radius,
        bool closed, Vector3 reference)
    {
        const int sides = 8;
        int start = vertices.Count;
        for (int index = 0; index < path.Length; index++)
        {
            int previous = closed ? (index + path.Length - 1) % path.Length : Mathf.Max(index - 1, 0);
            int next = closed ? (index + 1) % path.Length : Mathf.Min(index + 1, path.Length - 1);
            Vector3 tangent = (path[next] - path[previous]).normalized;
            Vector3 across = Vector3.Cross(tangent, reference).normalized;
            Vector3 outward = Vector3.Cross(across, tangent);
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.PI * 2f / sides;
                vertices.Add(path[index] + radius * (across * Mathf.Cos(angle) + outward * Mathf.Sin(angle)));
                if (!closed && index == path.Length - 1) continue;
                int current = start + index * sides;
                int following = start + next * sides;
                int adjacent = (side + 1) % sides;
                triangles.AddRange(new[] { current + side, following + side, current + adjacent,
                    current + adjacent, following + side, following + adjacent });
            }
        }
    }

    static void HeroineLock(Transform parent, string name, string assetName, Material material, List<Vector3> path, float width, float depth)
    {
        const int sides = 12;
        var points = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < path.Count; i++)
        {
            float t = i/(float)(path.Count-1);
            float taper = Mathf.Max(.10f,Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t*Mathf.PI)),.58f));
            Vector3 tangent = (path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(i-1,0)]).normalized;
            Vector3 cross = Vector3.Cross(tangent,Vector3.forward).normalized;
            Vector3 normal = Vector3.Cross(cross,tangent).normalized;
            for (int j = 0;j<sides;j++)
            {
                float a = j*Mathf.PI*2/sides;
                points.Add(path[i]+taper*(cross*Mathf.Cos(a)*width+normal*Mathf.Sin(a)*depth));
            }
        }
        for (int i = 0; i < path.Count-1; i++)
            for (int side = 0; side < sides; side++)
            {
                int a = i*sides+side;
                int b = i*sides+(side+1)%sides;
                triangles.AddRange(new[] { a,a+sides,b,b,a+sides,b+sides });
            }
        HeroineMesh(parent,name,assetName,material,HeroineNewMesh(points,triangles));
    }

    static void BuildRefinedLimbs(JEIAvatarMotion motion, int side, HeroinePalette p)
    {
        string mark = side < 0 ? "Left" : "Right";
        var thigh = Joint(motion.hips, mark + " thigh",new Vector3(side*.089f,-.028f,0));
        var shin = Joint(thigh,"Knee",new Vector3(0,-.376f,0));
        var foot = Joint(shin,"Ankle",new Vector3(0,-.372f,0));
        HeroineSkinnedLimb(thigh,shin,"Tapered denim leg","Refined_Denim_"+mark,p.trousers,.095f,new[]
        {
            new Vector4(-.723f,.064f,.071f,.003f), new Vector4(-.662f,.066f,.072f,-.006f),
            new Vector4(-.580f,.071f,.077f,-.012f), new Vector4(-.480f,.072f,.079f,-.010f),
            new Vector4(-.382f,.071f,.074f,.003f), new Vector4(-.329f,.073f,.081f,.002f),
            new Vector4(-.231f,.077f,.087f,0f), new Vector4(-.125f,.089f,.098f,0f),
            new Vector4(-.050f,.092f,.101f,0f), new Vector4(.012f,.084f,.095f,0f)
        });
        HeroineMesh(foot,"Suede ankle boot","Refined_Boot_"+mark,p.boot,HeroineProfileMesh(new[]
        {
            new Vector4(-.145f,.074f,.130f,.048f),new Vector4(-.116f,.075f,.130f,.048f),
            new Vector4(-.087f,.073f,.114f,.042f),new Vector4(-.066f,.066f,.091f,.018f),
            new Vector4(-.022f,.061f,.068f,-.002f),new Vector4(.044f,.066f,.067f,-.003f)
        }));
        HeroineMesh(foot,"Dark boot sole","Refined_Boot_Sole_"+mark,p.sole,HeroineProfileMesh(new[]
        {
            new Vector4(-.163f,.071f,.128f,.049f),new Vector4(-.151f,.077f,.134f,.049f),
            new Vector4(-.137f,.074f,.132f,.048f)
        }));

        var arm = Joint(motion.chest,mark+" shoulder",new Vector3(side*.166f,.378f,.002f));
        var forearm = Joint(arm,"Elbow",new Vector3(0,-.263f,0));
        HeroineSkinnedLimb(arm,forearm,"Seamless twill sleeve","Refined_Sleeve_"+mark,p.jacket,.079f,new[]
        {
            new Vector4(-.472f,.047f,.047f,.007f),new Vector4(-.430f,.048f,.051f,.003f),
            new Vector4(-.377f,.052f,.056f,0f),new Vector4(-.303f,.055f,.059f,0f),
            new Vector4(-.247f,.056f,.061f,0f),new Vector4(-.192f,.061f,.063f,0f),
            new Vector4(-.120f,.065f,.071f,0f),new Vector4(-.037f,.074f,.079f,0f),
            new Vector4(.010f,.066f,.065f,0f),new Vector4(.042f,.036f,.036f,0f)
        });
        HeroineMesh(forearm,"Structured sleeve cuff","Refined_Cuff_"+mark,p.trim,HeroineProfileMesh(new[]
        {
            new Vector4(-.219f,.045f,.047f,.006f),new Vector4(-.205f,.049f,.051f,.006f),
            new Vector4(-.174f,.049f,.051f,.003f)
        }));
        HeroineMesh(forearm, "Relaxed hand", "Refined_Hand_" + mark, p.skin, HeroineProfileMesh(new[]
        {
            new Vector4(-.307f, .011f, .011f, .019f), new Vector4(-.292f, .024f, .017f, .016f),
            new Vector4(-.272f, .029f, .021f, .013f), new Vector4(-.247f, .030f, .021f, .009f),
            new Vector4(-.227f, .025f, .022f, .007f), new Vector4(-.205f, .022f, .020f, .006f)
        }));
        HeroinePoint(forearm,"Thumb",new Vector3(-side*.027f,-.244f,.023f),new Vector3(.021f,.054f,.024f),p.skin,
            new Vector3(12,0,-side*17));

        if (side<0)
        {
            motion.leftThigh=thigh; motion.leftShin=shin; motion.leftFoot=foot;
            motion.leftArm=arm; motion.leftForearm=forearm;
        }
        else
        {
            motion.rightThigh=thigh; motion.rightShin=shin; motion.rightFoot=foot;
            motion.rightArm=arm; motion.rightForearm=forearm;
        }
    }

    static void HeroineSkinnedLimb(Transform upper, Transform lower, string name, string assetName, Material material,
        float blendSpan, Vector4[] sections)
    {
        var part = Joint(upper.parent,name,upper.localPosition);
        var mesh = HeroineProfileMesh(sections);
        var weights = new BoneWeight[mesh.vertexCount];
        var vertices = mesh.vertices;
        for (int i = 0;i<weights.Length;i++)
        {
            float t = Mathf.InverseLerp(lower.localPosition.y + blendSpan, lower.localPosition.y - blendSpan, vertices[i].y);
            float blend = Mathf.SmoothStep(0,1,t);
            weights[i] = blend <= .5f
                ? new BoneWeight { boneIndex0 = 0, boneIndex1 = 1, weight0 = 1 - blend, weight1 = blend }
                : new BoneWeight { boneIndex0 = 1, boneIndex1 = 0, weight0 = blend, weight1 = 1 - blend };
        }
        mesh.boneWeights = weights;
        mesh.bindposes = new[] { upper.worldToLocalMatrix*part.localToWorldMatrix,lower.worldToLocalMatrix*part.localToWorldMatrix };
        var renderer = part.gameObject.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = SaveHeroineMesh(assetName,mesh);
        renderer.bones = new[] { upper,lower };
        renderer.rootBone = upper;
        renderer.localBounds = new Bounds(Vector3.down * .29f,new Vector3(1.2f,1.7f,1.7f));
        renderer.sharedMaterial = material;
        renderer.enabled = false;
    }

    static void HeroinePoint(Transform parent, string name, Vector3 position, Vector3 size, Material material, Vector3 rotation = default)
    {
        var piece = Part(parent,name,PrimitiveType.Sphere,position,size,material);
        piece.transform.localRotation=Quaternion.Euler(rotation);
    }

    static Material HeroineMaterial(string name, Color color, float smoothness = .14f)
    {
        var path = HeroineFolder+"/"+name+".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name,color=color };
        material.SetFloat("_Smoothness",smoothness);
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    // Sections contain elevation, half-width, half-depth and fore-aft center.
    static Vector4 HeroineProfileAt(Vector4[] sections, float y)
    {
        int index=0;
        while (index<sections.Length-2 && y>sections[index+1].x) index++;
        return Vector4.Lerp(sections[index],sections[index+1],Mathf.InverseLerp(sections[index].x,sections[index+1].x,y));
    }

    static float HeroineSurfaceDepth(Vector4[] sections, float x, float y)
    {
        Vector4 profile=HeroineProfileAt(sections,y);
        float nx=Mathf.Clamp(x/profile.y,-1,1);
        return profile.w+profile.z*Mathf.Sqrt(1-nx*nx);
    }

    static Mesh HeroineProfileMesh(Vector4[] sections, Func<float,float,float> sculpture = null)
    {
        bool face = sculpture != null;
        int sides = face ? 96 : 28;
        int stride = face ? sides + 1 : sides;
        int bands = (sections.Length - 1) * 4;
        var points = new List<Vector3>();
        var triangles = new List<int>();
        var uv = new List<Vector2>();
        Vector4 first = sections[0];
        Vector4 last = sections[sections.Length - 1];
        for (int band = 0; band <= bands; band++)
        {
            int low = Mathf.Min(band / 4, sections.Length - 2);
            Vector4 section = Vector4.Lerp(sections[low], sections[low + 1], (band - low * 4) / 4f);
            for (int side = 0; side < stride; side++)
            {
                float u = side / (float)sides;
                float angle = (u - (face ? .5f : 0f)) * Mathf.PI * 2f;
                float x = section.y * Mathf.Sin(angle);
                float forward = Mathf.Cos(angle);
                float z = section.w + section.z * forward;
                if (face)
                {
                    z += sculpture(x, section.x) * Mathf.Clamp01(forward);
                    uv.Add(new Vector2(u, Mathf.InverseLerp(first.x, last.x, section.x)));
                }
                points.Add(new Vector3(x, section.x, z));
            }
        }
        for (int band = 0; band < bands; band++)
            for (int side = 0; side < sides; side++)
            {
                int a = band * stride + side;
                int b = band * stride + (side + 1) % stride;
                triangles.AddRange(new[] { a, b, a + stride, b, b + stride, a + stride });
            }
        int bottom = points.Count;
        int top = bottom + 1;
        points.Add(new Vector3(0, first.x, first.w));
        points.Add(new Vector3(0, last.x, last.w));
        for (int side = 0; side < sides; side++)
        {
            int next = (side + 1) % stride;
            triangles.AddRange(new[] { bottom, next, side, top, bands * stride + side, bands * stride + next });
        }

        Mesh mesh = HeroineNewMesh(points, triangles);
        if (face)
        {
            uv.Add(new Vector2(.5f, 0));
            uv.Add(new Vector2(.5f, 1));
            mesh.SetUVs(0, uv);
            var normals = mesh.normals;
            for (int band = 0; band <= bands; band++)
            {
                int seam = band * stride;
                Vector3 smooth = (normals[seam] + normals[seam + sides]).normalized;
                normals[seam] = smooth;
                normals[seam + sides] = smooth;
            }
            mesh.normals = normals;
        }
        return mesh;
    }

    static Mesh HeroineNewMesh(List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static MeshRenderer HeroineMesh(Transform parent, string name, string assetName, Material material, Mesh mesh)
    {
        var node=Joint(parent,name,Vector3.zero).gameObject;
        node.AddComponent<MeshFilter>().sharedMesh=SaveHeroineMesh(assetName,mesh);
        var renderer=node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.enabled=false;
        return renderer;
    }

    static Mesh SaveHeroineMesh(string assetName, Mesh mesh)
    {
        string path=HeroineFolder+"/"+assetName+".asset";
        mesh.name=assetName;
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
        // Refresh render buffers while preserving the asset's scene references.
        existing.Clear(keepVertexLayout: false);
        existing.indexFormat = mesh.indexFormat;
        existing.vertices = mesh.vertices;
        existing.normals = mesh.normals;
        var uv = mesh.uv;
        if (uv.Length > 0) existing.uv = uv;
        existing.subMeshCount = mesh.subMeshCount;
        for (int index = 0; index < mesh.subMeshCount; index++)
            existing.SetTriangles(mesh.GetTriangles(index), index);
        existing.bindposes = mesh.bindposes;
        var weights = mesh.boneWeights;
        if (weights.Length > 0) existing.boneWeights = weights;
        existing.bounds = mesh.bounds;
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }
}
