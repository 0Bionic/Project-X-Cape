#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Unity Editor setup utilities for M3.2, Pixel Sprite Importers, Combat SFX,
/// Upbeat CC0 Music, 5-Layer Aerospace Parallax, Sharp Glorb Sprites, and Main Menu.
/// Never modifies Phase 1.unity or Phase 2.unity!
/// </summary>
public static class Phase3SetupTool
{
    const string Phase31ScenePath = "Assets/Scenes/Phase 3-1.unity";
    const string Phase32ScenePath = "Assets/Scenes/Phase 3-2.unity";
    const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    const string Phase3SpritesRoot = "Assets/Sprites/Phase3";
    const string GlorbSpritesRoot = "Assets/Sprites/3 Dude_Monster";

    [MenuItem("Project X-Cape/0. Setup EVERYTHING (One-Click M3.2 + Polish + Parallax + Audio)")]
    public static void SetupEverythingOneClick()
    {
        ConfigurePixelArtImportSettings();
        FixPhase31CameraZoom();
        SetupPhase32Scene();
        CreateMainMenuScene();
        ConfigureBuildSettings();
        EditorSceneManager.OpenScene(Phase32ScenePath, OpenSceneMode.Single);
        Debug.Log("[Phase3SetupTool] ALL DONE! Sharp Glorb sprites, wider zoom, combat SFX, upbeat music, 5-layer aerospace parallax, and scenes configured!");
    }

    [MenuItem("Project X-Cape/1. Configure Pixel Sprite Importers (Phase 3 + Sharp Glorb)")]
    public static void ConfigurePixelArtImportSettings()
    {
        int updated = 0;

        // A. Fix blurry running/jumping/attacking Glorb sprites without touching existing slice layout or PPU
        string[] glorbGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { GlorbSpritesRoot });
        for (int i = 0; i < glorbGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(glorbGuids[i]);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                continue;

            bool needsSave = false;
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                needsSave = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                needsSave = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                needsSave = true;
            }

            if (needsSave)
            {
                importer.SaveAndReimport();
                updated++;
            }
        }

        // B. Configure all Phase 3 sprites cleanly
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Phase3SpritesRoot });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                continue;

            bool isEndingRocket = path.Contains("/Ending/");
            bool isTile = path.Contains("/Environment/Tiles/");
            bool isParallax = path.Contains("/Environment/Parallax/");

            float ppu = 32f;
            if (path.Contains("/Hearts/") || path.Contains("/Crosshairs/")) ppu = 16f;
            else if (path.Contains("/Drone/")) ppu = 48f;
            else if (path.Contains("/SlashVFX/") || path.Contains("/ExplosionVFX/") || path.Contains("/DashVFX/")) ppu = 32f;
            else if (isTile) ppu = 16f;
            else if (isParallax) ppu = 16f;
            else if (isEndingRocket) ppu = 100f;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = ppu;

            if (isTile || isParallax)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }

            importer.SaveAndReimport();
            updated++;
        }

        AssetDatabase.Refresh();
        Debug.Log($"[Phase3SetupTool] Configured crisp Point/Uncompressed pixel-art settings on {updated} textures (including Glorb Run/Jump/Attack).");
    }

    [MenuItem("Project X-Cape/2. Fix Phase 3-1 Camera Zoom")]
    public static void FixPhase31CameraZoom()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Phase31ScenePath) == null)
            return;

        Scene scene = EditorSceneManager.OpenScene(Phase31ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            return;

        Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (cam != null && cam.orthographic && cam.orthographicSize < 5f)
        {
            cam.orthographicSize = 6.5f;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Phase3SetupTool] Updated Phase 3-1 Main Camera orthographicSize to 6.5.");
        }
    }

    [MenuItem("Project X-Cape/3. Setup Phase 3-2 Scene (M3.2 + Parallax + Audio + Sprites)")]
    public static void SetupPhase32Scene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.OpenScene(Phase32ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[Phase3SetupTool] Could not open {Phase32ScenePath}");
            return;
        }

        // Load vetted sprites
        Sprite heartFull = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Hearts/Heart_Full.png");
        Sprite heartEmpty = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Hearts/Heart_Empty.png");
        Sprite pickupAmmo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Pickups/Pickup_Ammo.png");
        Sprite pickupHealth = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Pickups/Pickup_Health.png");
        Sprite targetReticle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Crosshairs/TargetReticle.png");
        Sprite missileSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Projectiles/SpaceYMissile.png");
        Sprite bulletSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Projectiles/PlayerPlasmaBullet.png");
        Sprite emptyRocketSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Ending/Elon_Rocket_Empty.png");
        Sprite detachedFaceSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Ending/Elon_Face_Detached.png");

        Sprite[] slashFrames = LoadSpriteSequence("Assets/Sprites/Phase3/SlashVFX/slash_ice_", 8);
        Sprite[] explosionFrames = LoadSpriteSequence("Assets/Sprites/Phase3/ExplosionVFX/explosion_fire_", 12);
        Sprite[] dashPuffFrames = LoadSpriteSequence("Assets/Sprites/Phase3/DashVFX/smoke_puff_ice_", 10);
        Sprite[] droneFlyFrames = LoadSpriteSequence("Assets/Sprites/Phase3/Drone/Drone_Fly_", 5);
        Sprite[] droneAttackFrames = LoadSpriteSequence("Assets/Sprites/Phase3/Drone/Drone_Attack_", 8);
        Sprite[] droneDeathFrames = LoadSpriteSequence("Assets/Sprites/Phase3/Drone/Drone_Death_", 12);

        // Load CC0 UI Pop, Music & Combat SFX
        AudioClip clickPop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/pluck_001.ogg");
        AudioClip hoverPop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/tick_001.ogg");
        AudioClip bossMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Boss_Fight_Bounce.mp3");

        AudioClip sfxShootPlasma = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_shoot_plasma.wav");
        AudioClip sfxShootLaser = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_shoot_laser.wav");
        AudioClip sfxMeleeSlash = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_melee_slash.wav");
        AudioClip sfxPogoClang = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_pogo_clang.wav");
        AudioClip sfxDryFire = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_dryfire.wav");
        AudioClip sfxHitMetal = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_hit_metal.wav");
        AudioClip sfxHitOrganic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_hit_organic.wav");
        AudioClip sfxPickupLoot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_pickup_loot.wav");
        AudioClip sfxExplosion = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_explosion.wav");
        AudioClip sfxMissileLaunch = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_missile_launch.wav");
        AudioClip sfxCarBrake = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_car_brake.wav");
        AudioClip sfxAlarmWarning = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_alarm_warning.wav");
        AudioClip sfxPlayerHurt = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_player_hurt.wav");
        AudioClip sfxDashWhoosh = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_dash_whoosh.wav");
        AudioClip sfxJump = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_jump.wav");
        AudioClip sfxRockThrow = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_rock_throw.wav");

        // 1. Player: Phase 1 base stats + movementScale = 9.87 + Dash Trail & Puff VFX + SFX
        Phase1Controller player = Object.FindAnyObjectByType<Phase1Controller>();
        if (player != null)
        {
            SerializedObject playerSo = new SerializedObject(player);
            SetFloatIfFound(playerSo, "movementScale", 9.87f);
            SetFloatIfFound(playerSo, "moveSpeedMultiplier", 1f);
            SetFloatIfFound(playerSo, "maxSpeed", 2f);
            SetFloatIfFound(playerSo, "acceleration", 10f);
            SetFloatIfFound(playerSo, "deceleration", 12f);
            SetFloatIfFound(playerSo, "jumpHeight", 0.45f);
            SetFloatIfFound(playerSo, "gravity", 15f);
            SetFloatIfFound(playerSo, "dashSpeed", 4f);
            SetFloatIfFound(playerSo, "dashAcceleration", 16f);
            SetSpriteArrayIfFound(playerSo, "dashPuffFrames", dashPuffFrames);
            SetObjectIfFound(playerSo, "dashSound", sfxDashWhoosh);
            SetObjectIfFound(playerSo, "jumpSound", sfxJump);
            playerSo.ApplyModifiedProperties();

            PlayerHealth health = player.GetComponent<PlayerHealth>();
            if (health == null)
                health = player.gameObject.AddComponent<PlayerHealth>();
            SerializedObject healthSo = new SerializedObject(health);
            SetObjectIfFound(healthSo, "hurtClip", sfxPlayerHurt);
            healthSo.ApplyModifiedProperties();

            Phase3PlayerCombat combat = player.GetComponent<Phase3PlayerCombat>();
            if (combat == null)
                combat = player.gameObject.AddComponent<Phase3PlayerCombat>();

            SerializedObject combatSo = new SerializedObject(combat);
            SetObjectIfFound(combatSo, "bulletSpriteOverride", bulletSprite);
            SetSpriteArrayIfFound(combatSo, "slashAnimationFrames", slashFrames);
            SetFloatIfFound(combatSo, "bulletSpeed", 28f);
            SetFloatIfFound(combatSo, "bulletAcceleration", 110f);
            SetFloatIfFound(combatSo, "bulletMaxSpeed", 74f);
            SetObjectIfFound(combatSo, "shootPlasmaClip", sfxShootPlasma);
            SetObjectIfFound(combatSo, "shootLaserClip", sfxShootLaser);
            SetObjectIfFound(combatSo, "meleeSlashClip", sfxMeleeSlash);
            SetObjectIfFound(combatSo, "pogoClangClip", sfxPogoClang);
            SetObjectIfFound(combatSo, "dryFireClip", sfxDryFire);
            combatSo.ApplyModifiedProperties();
        }

        // 2. Main Camera: Wider CarMode zoom (10.5) & disable W/S vertical camera look in Phase 3-2
        Camera mainCam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (mainCam != null && mainCam.orthographic)
        {
            mainCam.orthographicSize = 10.5f;
            mainCam.backgroundColor = new Color(0.75f, 0.84f, 0.85f, 1f);
        }

        Phase1CameraFollow camFollow = Object.FindAnyObjectByType<Phase1CameraFollow>();
        if (camFollow != null)
        {
            SerializedObject camSo = new SerializedObject(camFollow);
            SerializedProperty allowLook = camSo.FindProperty("allowVerticalLook");
            if (allowLook != null)
                allowLook.boolValue = false;
            camSo.ApplyModifiedProperties();
        }

        // 3. BottomWall_Death: Mark as pit hazard
        collision_kill[] killZones = Object.FindObjectsByType<collision_kill>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < killZones.Length; i++)
        {
            if (killZones[i].gameObject.name.Contains("BottomWall"))
            {
                SerializedObject kzSo = new SerializedObject(killZones[i]);
                SerializedProperty pitProp = kzSo.FindProperty("isPitFallHazard");
                if (pitProp != null)
                    pitProp.boolValue = true;
                kzSo.ApplyModifiedProperties();
            }
        }

        // 4. ElonMusk: Wire HitFeedback2D, LootDropper (sprites + global hit/pickup SFX), Boss sprites & Boss SFX
        ElonMuskController boss = Object.FindAnyObjectByType<ElonMuskController>();
        if (boss != null)
        {
            HitFeedback2D fb = boss.GetComponent<HitFeedback2D>();
            if (fb == null)
                fb = boss.gameObject.AddComponent<HitFeedback2D>();
            SerializedObject fbSo = new SerializedObject(fb);
            SetObjectIfFound(fbSo, "hitSfxClip", sfxHitMetal);
            SetObjectIfFound(fbSo, "deathSfxClip", sfxExplosion);
            fbSo.ApplyModifiedProperties();

            LootDropper dropper = boss.GetComponent<LootDropper>();
            if (dropper == null)
                dropper = boss.gameObject.AddComponent<LootDropper>();

            SerializedObject dropSo = new SerializedObject(dropper);
            SetObjectIfFound(dropSo, "ammoSpriteOverride", pickupAmmo);
            SetObjectIfFound(dropSo, "healthSpriteOverride", pickupHealth);
            SetObjectIfFound(dropSo, "defaultMetalHitClip", sfxHitMetal);
            SetObjectIfFound(dropSo, "defaultOrganicHitClip", sfxHitOrganic);
            SetObjectIfFound(dropSo, "defaultExplosionClip", sfxExplosion);
            SetObjectIfFound(dropSo, "defaultPickupClip", sfxPickupLoot);
            dropSo.ApplyModifiedProperties();

            SerializedObject bossSo = new SerializedObject(boss);
            SetFloatIfFound(bossSo, "maxHealth", 220f);
            SetFloatIfFound(bossSo, "currentHealth", 220f);
            SetFloatIfFound(bossSo, "carToRocketHealthPercent", 0.55f);
            SetFloatIfFound(bossSo, "carMaxSpeed", 13f);
            SetFloatIfFound(bossSo, "rocketFlySpeed", 11f);
            SetFloatIfFound(bossSo, "rocketCameraSize", 14.5f);
            SetObjectIfFound(bossSo, "customReticleSprite", targetReticle);
            SetObjectIfFound(bossSo, "missileSpriteOverride", missileSprite);
            SetObjectIfFound(bossSo, "emptyRocketSprite", emptyRocketSprite);
            SetObjectIfFound(bossSo, "detachedFaceSprite", detachedFaceSprite);
            SetSpriteArrayIfFound(bossSo, "explosionFrames", explosionFrames);
            SetSpriteArrayIfFound(bossSo, "droneFlyFrames", droneFlyFrames);
            SetSpriteArrayIfFound(bossSo, "droneAttackFrames", droneAttackFrames);
            SetSpriteArrayIfFound(bossSo, "droneDeathFrames", droneDeathFrames);
            SetObjectIfFound(bossSo, "rockThrowClip", sfxRockThrow);
            SetObjectIfFound(bossSo, "carBrakeWarningClip", sfxCarBrake);
            SetObjectIfFound(bossSo, "missileLaunchClip", sfxMissileLaunch);
            SetObjectIfFound(bossSo, "explosionClip", sfxExplosion);
            SetObjectIfFound(bossSo, "alarmWarningClip", sfxAlarmWarning);
            bossSo.ApplyModifiedProperties();
        }

        // 5. Scene Music Player (Upbeat CC0 Arcade Boss Music!)
        SceneMusicPlayer musicPlayer = Object.FindAnyObjectByType<SceneMusicPlayer>();
        if (musicPlayer == null)
        {
            GameObject musicObj = new GameObject("Phase32_MusicPlayer");
            musicPlayer = musicObj.AddComponent<SceneMusicPlayer>();
        }
        SerializedObject musicSo = new SerializedObject(musicPlayer);
        SetObjectIfFound(musicSo, "musicTrack", bossMusic);
        SetFloatIfFound(musicSo, "baseVolume", 0.45f);
        musicSo.ApplyModifiedProperties();

        // 6. Phase3BossHUD: Wire Minecraft Pixel Hearts & Kenney Pop SFX
        Phase3BossHUD hud = Object.FindAnyObjectByType<Phase3BossHUD>();
        if (hud == null)
        {
            GameObject hudObj = new GameObject("Phase3BossHUD");
            hud = hudObj.AddComponent<Phase3BossHUD>();
        }

        SerializedObject hudSo = new SerializedObject(hud);
        SetObjectIfFound(hudSo, "fullHeartSpriteOverride", heartFull);
        SetObjectIfFound(hudSo, "emptyHeartSpriteOverride", heartEmpty);
        SetObjectIfFound(hudSo, "menuClickPopClip", clickPop);
        SetObjectIfFound(hudSo, "menuHoverPopClip", hoverPop);
        hudSo.ApplyModifiedProperties();

        // 7. Replace placeholder platforms & build 5-layer Aerospace Industrial Parallax + Foreground Gantries!
        BuildAerospaceEnvironmentAndSkinPlatforms();

        EnsureInputSystemEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase3SetupTool] Phase 3-2 fully polished with aerospace parallax, tiled steel/hazard platforms, upbeat boss music, and combat SFX!");
    }

    static void BuildAerospaceEnvironmentAndSkinPlatforms()
    {
        Sprite floorTile = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Environment/Tiles/FloorTile_Steel.png");
        Sprite hazardTile = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Environment/Tiles/PlatformTile_Hazard.png");
        Sprite gantryPillar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Phase3/Environment/Tiles/ForegroundGantryPillar.png");

        // Skin existing arena platforms cleanly using child Tiled SpriteRenderers (100% preserves BoxCollider2D physics!)
        SkinPlatformObject("Floor", floorTile, 0);
        SkinPlatformObject("SpawnPlatform", floorTile, 0);
        SkinPlatformObject("PlatForm1", hazardTile, 1);
        SkinPlatformObject("PlatForm1 (1)", hazardTile, 1);
        SkinPlatformObject("PlatForm1 (2)", hazardTile, 1);

        // Rebuild idempotent Parallax & Props container
        GameObject existingEnv = GameObject.Find("Phase32_ParallaxEnvironment");
        if (existingEnv != null)
            Object.DestroyImmediate(existingEnv);

        GameObject envRoot = new GameObject("Phase32_ParallaxEnvironment");

        // 5-Layer Aerospace Industrial Refinery Parallax Backdrop
        float[] parallaxXFactors = { 0.94f, 0.80f, 0.62f, 0.42f, 0.22f };
        float[] parallaxYFactors = { 0.85f, 0.48f, 0.32f, 0.18f, 0.08f };
        int[] sortingOrders = { -50, -40, -30, -20, -10 };
        float[] layerYOffsets = { 6.5f, 5.5f, 4.5f, 3.8f, 3.0f };

        for (int i = 0; i < 5; i++)
        {
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/Phase3/Environment/Parallax/Industrial_Parallax_{i + 1}.png");
            if (bgSprite == null)
                continue;

            GameObject layerObj = new GameObject($"ParallaxLayer_{i + 1}");
            layerObj.transform.SetParent(envRoot.transform, false);
            layerObj.transform.position = new Vector3(-2f, layerYOffsets[i], 0f);
            layerObj.transform.localScale = new Vector3(1.45f, 1.45f, 1f);

            SpriteRenderer sr = layerObj.AddComponent<SpriteRenderer>();
            sr.sprite = bgSprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(180f, bgSprite.bounds.size.y);
            sr.sortingOrder = sortingOrders[i];
            // Subtle cool aerospace dusk tint on deeper layers so white/cyan characters pop clearly
            sr.color = i == 0 ? new Color(0.84f, 0.90f, 0.94f, 1f) : new Color(0.92f, 0.95f, 1f, 1f);

            ParallaxLayer2D para = layerObj.AddComponent<ParallaxLayer2D>();
            para.Configure(parallaxXFactors[i], parallaxYFactors[i], lockY: i == 0);
        }

        // Foreground Depth Occluder Beams (render IN FRONT of Glorb & Elon, scroll FASTER than camera!)
        if (gantryPillar != null)
        {
            float[] fgPositionsX = { -27f, 29f };
            for (int i = 0; i < fgPositionsX.Length; i++)
            {
                GameObject fg = new GameObject($"ForegroundGantryOccluder_{i + 1}");
                fg.transform.SetParent(envRoot.transform, false);
                fg.transform.position = new Vector3(fgPositionsX[i], 3.5f, 0f);
                fg.transform.localScale = new Vector3(1.25f, 1.45f, 1f);

                SpriteRenderer sr = fg.AddComponent<SpriteRenderer>();
                sr.sprite = gantryPillar;
                sr.sortingOrder = 15; // In front of player/boss for genuine foreground depth!

                ParallaxLayer2D para = fg.AddComponent<ParallaxLayer2D>();
                para.Configure(-0.18f, -0.06f, lockY: false);
            }
        }

        // Non-colliding Aerospace Launchpad Props (crates, barrels, caution sign) behind characters (sortingOrder = -2)
        PlaceDecoProp(envRoot.transform, "Prop_CrateLeft", "Assets/Sprites/Phase3/Environment/Props/Box1.png", new Vector3(-25.5f, -1.6f, 0f), 1.6f, -2);
        PlaceDecoProp(envRoot.transform, "Prop_WarningBoard", "Assets/Sprites/Phase3/Environment/Props/Board1.png", new Vector3(-11.5f, -1.4f, 0f), 1.7f, -2);
        PlaceDecoProp(envRoot.transform, "Prop_CrateRight", "Assets/Sprites/Phase3/Environment/Props/Box2.png", new Vector3(26.5f, -1.6f, 0f), 1.7f, -2);
        PlaceDecoProp(envRoot.transform, "Prop_BarrelRight", "Assets/Sprites/Phase3/Environment/Props/Barrel1.png", new Vector3(24.5f, -1.75f, 0f), 1.6f, -2);
    }

    static void SkinPlatformObject(string objName, Sprite tileSprite, int sortingOrder)
    {
        if (tileSprite == null)
            return;

        GameObject go = GameObject.Find(objName);
        if (go == null)
            return;

        // Keep original collider completely intact; hide plain placeholder white square renderer
        SpriteRenderer baseSr = go.GetComponent<SpriteRenderer>();
        if (baseSr != null)
            baseSr.enabled = false;

        Transform existingArt = go.transform.Find("TiledPlatformArt");
        if (existingArt != null)
            Object.DestroyImmediate(existingArt.gameObject);

        GameObject art = new GameObject("TiledPlatformArt");
        art.transform.SetParent(go.transform, false);
        art.transform.localPosition = Vector3.zero;
        // Neutralize parent scale so Tiled SpriteRenderer renders crisp unstretched pixels matching collider bounds
        Vector3 parentScale = go.transform.localScale;
        float sx = Mathf.Abs(parentScale.x) > 0.001f ? parentScale.x : 1f;
        float sy = Mathf.Abs(parentScale.y) > 0.001f ? parentScale.y : 1f;
        art.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f);

        BoxCollider2D col = go.GetComponent<BoxCollider2D>();
        float worldW = (col != null ? col.size.x : 1f) * sx;
        float worldH = (col != null ? col.size.y : 1f) * sy;

        SpriteRenderer sr = art.AddComponent<SpriteRenderer>();
        sr.sprite = tileSprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = new Vector2(worldW, Mathf.Max(worldH, 1.15f));
        sr.sortingOrder = sortingOrder;
    }

    static void PlaceDecoProp(Transform parent, string name, string assetPath, Vector3 pos, float scale, int sortingOrder)
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (s == null)
            return;

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = sortingOrder;
    }

    [MenuItem("Project X-Cape/4. Create MainMenu Scene")]
    public static void CreateMainMenuScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 1f);
        }

        EnsureInputSystemEventSystem();

        GameObject menuObj = new GameObject("MainMenuController");
        MainMenuController menu = menuObj.AddComponent<MainMenuController>();

        AudioClip clickPop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/pluck_001.ogg");
        AudioClip hoverPop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/tick_001.ogg");
        SerializedObject menuSo = new SerializedObject(menu);
        SetObjectIfFound(menuSo, "clickPopClip", clickPop);
        SetObjectIfFound(menuSo, "hoverPopClip", hoverPop);
        menuSo.ApplyModifiedProperties();

        // Upbeat fun Mario-style chiptune music on Main Menu
        AudioClip menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/fasttheme.ogg");
        SceneMusicPlayer mp = menuObj.AddComponent<SceneMusicPlayer>();
        SerializedObject mpSo = new SerializedObject(mp);
        SetObjectIfFound(mpSo, "musicTrack", menuMusic);
        SetFloatIfFound(mpSo, "baseVolume", 0.42f);
        mpSo.ApplyModifiedProperties();

        EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        Debug.Log($"[Phase3SetupTool] Created {MainMenuScenePath} with Kenney pop SFX and upbeat chiptune music!");
    }

    [MenuItem("Project X-Cape/5. Configure Build Settings (All Phases)")]
    public static void ConfigureBuildSettings()
    {
        string[] orderedPaths =
        {
            MainMenuScenePath,
            "Assets/Scenes/Phase 1.unity",
            "Assets/Scenes/Phase 2.unity",
            Phase31ScenePath,
            Phase32ScenePath
        };

        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        for (int i = 0; i < orderedPaths.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(orderedPaths[i]) != null)
                scenes.Add(new EditorBuildSettingsScene(orderedPaths[i], true));
            else
                Debug.LogWarning($"[Phase3SetupTool] Skipping missing scene: {orderedPaths[i]}");
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[Phase3SetupTool] Build Settings updated with {scenes.Count} scenes.");
    }

    static Sprite[] LoadSpriteSequence(string pathPrefix, int count)
    {
        List<Sprite> list = new List<Sprite>();
        for (int i = 0; i < count; i++)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>($"{pathPrefix}{i:00}.png");
            if (s != null)
                list.Add(s);
        }
        return list.ToArray();
    }

    static void EnsureInputSystemEventSystem()
    {
        EventSystem es = Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            es = esObj.AddComponent<EventSystem>();
        }

        if (es.GetComponent<InputSystemUIInputModule>() == null)
            es.gameObject.AddComponent<InputSystemUIInputModule>();

        StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
        if (legacy != null)
            Object.DestroyImmediate(legacy);
    }

    static void SetFloatIfFound(SerializedObject so, string propName, float value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            prop.floatValue = value;
    }

    static void SetObjectIfFound(SerializedObject so, string propName, Object obj)
    {
        if (obj == null)
            return;
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null && prop.propertyType == SerializedPropertyType.ObjectReference)
            prop.objectReferenceValue = obj;
    }

    static void SetSpriteArrayIfFound(SerializedObject so, string propName, Sprite[] sprites)
    {
        if (sprites == null || sprites.Length == 0)
            return;
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null && prop.isArray)
        {
            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
#endif
