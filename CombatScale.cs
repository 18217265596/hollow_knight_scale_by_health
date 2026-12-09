using System;
using System.Reflection;
using GlobalEnums;
using Modding;
using UnityEngine;

namespace GodhomeMaskScale
{
    public sealed partial class MaskScaleMod : Mod
    {
        private const int Slot = 1;
        private const int StartingMasks = 5;
        private const string FifthPantheonScene = "GG_Atrium_Roof";
        private const string FifthPantheonBench = "RestBench (1)";
        private const int BenchRespawnType = 1;
        private const string FifthPantheonKey = "bossDoorStateTier5";
        private static MultiplierProfile profile = new MultiplierProfile();
        private static bool throwawayTest = false;
        private bool openingSession;
        private bool initialCheckpoint;
        private HeroController currentHero;
        private tk2dSprite knightSprite;
        private MeshFilter knightMeshFilter;
        private Vector3[] scaledVertices;
        private Vector2 hurtboxFoot;
        private string fifthEntryScene;
        private static readonly FieldInfo NativeSpriteVertices = typeof(tk2dSprite).GetField("meshVertices", BindingFlags.Instance | BindingFlags.NonPublic);
        private BoxCollider2D hurtbox;
        private HeroBox heroBox;
        private Vector2 hurtboxSize;
        private Vector2 hurtboxOffset;
        private float appliedFactor = 1f;
        private static readonly string[] AttackNames = {
            "Great Slash", "Dash Slash", "Cyclone Slash", "Sharp Shadow", "Thorn Hit", "SuperDash Damage",
            "Q Fall Damage", "Q Slam", "Q Slam 2", "Q Mega", "Q Pillar", "Q1 Pillar",
            "Scr Heads", "Scr Heads 2", "Scr Base", "Scr Base 2",
            "SD Charge", "SD Charge Wall", "SD Charge Glow", "SD Burst", "SD Burst Glow", "SD Trail", "SD Energy",
            "SD Crystal Burst GL", "SD Crystal Burst GR", "SD Crystal Burst W"
        };
        private static readonly string[] CompanionNames = { "Knight Hatchling", "Grimmchild", "Weaverling" };
        private static readonly string[] PooledAttacks = {
            "Grimmball", "Dung Explosion", "Knight Dung Cloud", "Knight Spore Cloud", "Knight Dung Trail",
            "Q Pillar", "Q1 Pillar", "Quake Pillar", "Quake Blast", "Scream Blast"
        };

        public MaskScaleMod() : base("Godhome Mask Scale") { }
        public override string GetVersion() { return "1.1.0"; }

        public override void Initialize()
        {
#if PORTABLE
            var marker = typeof(GameManager).Assembly.GetType("GodhomeMaskScale.IsolatedBuild");
            if (marker == null) return;
            var settings = marker.GetField("MultiplierFile", BindingFlags.Public | BindingFlags.Static);
            if (settings != null)
            {
                try { profile = MultiplierProfile.Load((string)settings.GetRawConstantValue()); }
                catch (System.IO.IOException error) { LogWarn("Could not read multiplier settings: " + error.Message); }
                catch (UnauthorizedAccessException error) { LogWarn("Could not read multiplier settings: " + error.Message); }
            }
            openingSession = true;
            throwawayTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-maskScaleSmoke") >= 0;
            ModHooks.AfterSavegameLoadHook += OnSaveLoaded;
#endif
            On.PlayerData.AddGGPlayerDataOverrides += ConfigureNewGame;
            new MovementScale();
            ModHooks.HeroUpdateHook += OnHeroUpdate;
            ModHooks.ObjectPoolSpawnHook += OnPoolSpawn;
            On.PlayerData.MaxHealth += RestoreHealth;
            On.BossSequenceController.SetupNewSequence += StartPantheon;
            On.GameManager.FinishedEnteringScene += FinishPantheonEntry;
            On.tk2dSprite.Build += BuildKnightMesh;
            On.tk2dSprite.UpdateGeometryImpl += UpdateKnightGeometry;
            On.tk2dSprite.UpdateVerticesImpl += UpdateKnightVertices;
            On.NailSlash.StartSlash += ScaleSlash;
            On.HealthManager.TakeDamage += ScaleDamage;
            On.ExtraDamageable.GetDamageOfType += ScaleExtraDamage;
            On.HeroBox.CheckForDamage += RouteDamage;
            On.HutongGames.PlayMaker.FsmState.OnEnter += RestoreAtBench;
#if PORTABLE
            GameManager.instance.StartCoroutine(StartPractice());
            Log("Independent Godhome session armed.");
#else
            Log("Godseeker mode scaling and Modding API settings menu ready.");
#endif
        }

        internal static float Factor
        {
            get
            {
                return GetFactor(0);
            }
        }

        internal static float GetFactor(int category)
        {
            var data = PlayerData.instance;
            return data == null || !data.bossRushMode ? 1f : (float)(profile.Row(category)[Mathf.Clamp(data.health, 1, MultiplierProfile.Tiers) - 1] / 100.0);
        }

        private System.Collections.IEnumerator StartPractice()
        {
            if (throwawayTest)
                Log("Startup coroutine: scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ", UI=" + (bool)UIManager.instance);
            yield return null;
            var manager = GameManager.instance;

            bool checkedSlot = false;
            bool occupied = false;
            Log("Checking the private Godhome save slot.");
            Platform.Current.IsSaveSlotInUse(Slot, exists => { occupied = exists; checkedSlot = true; });
            while (!checkedSlot)
                yield return null;

            Log(occupied ? "Opening private Godhome slot 1." : "Creating private Godhome slot 1.");
            manager.profileID = Slot;
            if (occupied)
                manager.LoadGameFromUI(Slot);
            else
            {
                initialCheckpoint = true;
                manager.StartNewGame(false, true);
            }
        }

        private void ConfigureNewGame(On.PlayerData.orig_AddGGPlayerDataOverrides orig, PlayerData data)
        {
            orig(data);
            openingSession = true;
            StartAtFifthPantheonBench(data);
        }

        private void OnSaveLoaded(SaveGameData save)
        {
            if (openingSession && save.playerData.bossRushMode)
                StartAtFifthPantheonBench(save.playerData);
        }

        private static void StartAtFifthPantheonBench(PlayerData data)
        {
            data.respawnScene = FifthPantheonScene;
            data.respawnMarkerName = FifthPantheonBench;
            data.respawnType = BenchRespawnType;
            data.health = StartingMasks;
        }

        private void RestoreHealth(On.PlayerData.orig_MaxHealth orig, PlayerData data)
        {
            orig(data);
            if (fifthEntryScene != null && data.bossRushMode)
                SetEntryHealth(data);
            else if (data.bossRushMode && (data.atBench || openingSession))
                data.SetInt("health", StartingMasks);
        }

        private static void SetEntryHealth(PlayerData data)
        {
            data.SetInt("health", Mathf.Min(StartingMasks, data.CurrentMaxHealth));
        }

        private void StartPantheon(On.BossSequenceController.orig_SetupNewSequence orig, BossSequence sequence,
            BossSequenceController.ChallengeBindings bindings, string completionKey)
        {
            var data = PlayerData.instance;
            fifthEntryScene = data != null && data.bossRushMode && completionKey == FifthPantheonKey ? sequence.GetSceneAt(0) : null;
            orig(sequence, bindings, completionKey);
            if (fifthEntryScene != null) SetEntryHealth(data);
        }

        private void FinishPantheonEntry(On.GameManager.orig_FinishedEnteringScene orig, GameManager manager)
        {
            bool enteringFifth = fifthEntryScene != null && manager.sceneName == fifthEntryScene;
            if (enteringFifth)
            {
                var data = PlayerData.instance;
                SetEntryHealth(data);
                fifthEntryScene = null;
                ApplyKnightScale();
                Log("Fifth Pantheon entry: " + manager.sceneName + ", masks=" + data.health);
            }
            orig(manager);
            if (enteringFifth) manager.StartCoroutine(RefreshWhiteMasks());
        }

        private static void RestoreAtBench(On.HutongGames.PlayMaker.FsmState.orig_OnEnter orig, HutongGames.PlayMaker.FsmState state)
        {
            orig(state);
            if (state.Name != "Rest Burst" || state.Fsm.Name != "Bench Control") return;
            var data = PlayerData.instance;
            if (data == null || !data.bossRushMode) return;
            data.SetInt("health", StartingMasks);
            GameManager.instance.StartCoroutine(RefreshWhiteMasks());
        }

        private static System.Collections.IEnumerator RefreshWhiteMasks()
        {
            // The stock full-heal event queues fill animations even when the final health is lower.
            yield return null;
            var data = PlayerData.instance;
            var maskRoot = FindMaskRoot();
            if (!maskRoot || data == null || !data.bossRushMode || data.equippedCharm_27) yield break;
            foreach (Transform mask in maskRoot)
            {
                var display = FSMUtility.LocateFSM(mask.gameObject, "health_display");
                if (!display || !display.isActiveAndEnabled) continue;
                int number = display.FsmVariables.GetFsmInt("Health Number").Value;
                if (number > data.CurrentMaxHealth || display.ActiveStateName == "Bound") continue;
                var full = display.FsmVariables.GetFsmGameObject("Idle Sprite").Value;
                if (!full) continue;
                if (number > data.health)
                {
                    full.GetComponent<MeshRenderer>().enabled = false;
                    var other = display.FsmVariables.GetFsmGameObject("Idle Sprite Other").Value;
                    if (other) other.GetComponent<MeshRenderer>().enabled = false;
                    mask.GetComponent<MeshRenderer>().enabled = true;
                    display.SetState("Empty");
                }
                else display.SetState("Idle");
            }
        }

        private static Transform FindMaskRoot()
        {
            var cameras = GameCameras.instance;
            return cameras && cameras.hudCanvas ? cameras.hudCanvas.transform.Find("Health") : null;
        }

        private void OnHeroUpdate()
        {
            var hero = HeroController.instance;
            var data = PlayerData.instance;
            if (!hero || data == null || !data.bossRushMode)
            {
                if (hero && currentHero == hero) ApplyKnightScale();
                return;
            }

            if (currentHero != hero)
            {
                currentHero = hero;
                knightSprite = hero.GetComponent<tk2dSprite>();
                knightMeshFilter = hero.GetComponent<MeshFilter>();
                var terrainBody = hero.GetComponent<BoxCollider2D>();
                heroBox = hero.GetComponentInChildren<HeroBox>(true);
                hurtbox = heroBox ? heroBox.GetComponent<BoxCollider2D>() : null;
                if (hurtbox && hurtbox.isTrigger)
                {
                    hurtboxSize = hurtbox.size;
                    hurtboxOffset = hurtbox.offset;
                    float footY = terrainBody ? terrainBody.offset.y - terrainBody.size.y * .5f : 0f;
                    hurtboxFoot = hurtbox.transform.InverseTransformPoint(hero.transform.TransformPoint(new Vector3(0f, footY, 0f)));
                    AddTerrainHazardTrigger();
                }
                else LogError("The Knight's combat-only trigger was not found.");

                foreach (var child in hero.GetComponentsInChildren<Transform>(true))
                    if (Array.IndexOf(AttackNames, PrefabName(child.gameObject)) >= 0 && !child.GetComponent<NailSlash>())
                        AddEffect(child.gameObject).ScaleAnchor = true;

                appliedFactor = -1f;
            }

            if (openingSession && GameManager.instance.gameState == GameState.PLAYING)
            {
                openingSession = false;
                if (data.health != StartingMasks)
                    data.SetInt("health", StartingMasks);
                GameManager.instance.StartCoroutine(RefreshWhiteMasks());
                Log("Practice ready: " + GameManager.instance.sceneName + ", masks=" + data.health);
                if (initialCheckpoint)
                {
                    initialCheckpoint = false;
                    GameManager.instance.SaveGame();
                }
                if (throwawayTest)
                    hero.StartCoroutine(SmokeCheck(hero));
            }
            ApplyKnightScale();
        }

        private void AddTerrainHazardTrigger()
        {
            var fixedTrigger = new GameObject("Godhome Environment Hazards");
            fixedTrigger.layer = heroBox.gameObject.layer;
            fixedTrigger.transform.SetParent(heroBox.transform, false);
            var collider = fixedTrigger.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = hurtboxSize;
            collider.offset = hurtboxOffset;
            fixedTrigger.AddComponent<TerrainHazardTrigger>().NativeBox = heroBox;
            fixedTrigger.AddComponent<HeroBox>();
        }

        private void RouteDamage(On.HeroBox.orig_CheckForDamage orig, HeroBox box, Collider2D other)
        {
            var terrain = box.GetComponent<TerrainHazardTrigger>();
            if (!terrain && box != heroBox)
            {
                orig(box, other);
                return;
            }
            var source = other.gameObject;
            var hazardFsm = FSMUtility.LocateFSM(source, "damages_hero");
            int hazardType;
            if (hazardFsm) hazardType = FSMUtility.GetInt(hazardFsm, "hazardType");
            else
            {
                var damage = source.GetComponent<DamageHero>();
                if (!damage) return;
                hazardType = damage.hazardType;
            }
            bool environmental = hazardType >= (int)HazardType.SPIKES && hazardType <= (int)HazardType.PIT;
            if (terrain && environmental) orig(terrain.NativeBox, other);
            if (!terrain && !environmental) orig(box, other);
        }

        private void ApplyKnightScale()
        {
            float factor = Factor;
            if (appliedFactor == factor)
                return;

            appliedFactor = factor;
            if (knightSprite) knightSprite.Build();
            if (hurtbox && hurtbox.isTrigger)
            {
                hurtbox.size = hurtboxSize * factor;
                hurtbox.offset = hurtboxFoot + (hurtboxOffset - hurtboxFoot) * factor;
            }
        }

        private void BuildKnightMesh(On.tk2dSprite.orig_Build orig, tk2dSprite sprite)
        {
            orig(sprite);
            AnchorKnightMesh(sprite);
        }

        private void UpdateKnightGeometry(On.tk2dSprite.orig_UpdateGeometryImpl orig, tk2dSprite sprite)
        {
            orig(sprite);
            AnchorKnightMesh(sprite);
        }

        private void UpdateKnightVertices(On.tk2dSprite.orig_UpdateVerticesImpl orig, tk2dSprite sprite)
        {
            orig(sprite);
            AnchorKnightMesh(sprite);
        }

        private void AnchorKnightMesh(tk2dSprite sprite)
        {
            if (!knightSprite || sprite != knightSprite || !knightMeshFilter || appliedFactor <= 0f || appliedFactor == 1f)
                return;
            var native = (Vector3[])NativeSpriteVertices.GetValue(sprite);
            var mesh = knightMeshFilter.sharedMesh;
            if (native == null || native.Length == 0 || !mesh || mesh.vertexCount != native.Length) return;
            if (scaledVertices == null || scaledVertices.Length != native.Length) scaledVertices = new Vector3[native.Length];

            // Keep each animation frame's original foot height above the unchanged terrain body.
            float pivotY = native[0].y;
            foreach (var vertex in native) pivotY = Mathf.Min(pivotY, vertex.y);
            for (int i = 0; i < native.Length; i++)
            {
                var vertex = native[i];
                scaledVertices[i] = new Vector3(vertex.x * appliedFactor, pivotY + (vertex.y - pivotY) * appliedFactor, vertex.z);
            }
            var nativeBounds = mesh.bounds;
            mesh.vertices = scaledVertices;
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.center = new Vector3(bounds.center.x, bounds.center.y, nativeBounds.center.z);
            bounds.extents = new Vector3(bounds.extents.x, bounds.extents.y, nativeBounds.extents.z);
            mesh.bounds = bounds;
        }

        private static void ScaleSlash(On.NailSlash.orig_StartSlash orig, NailSlash slash)
        {
            var scale = slash.GetComponent<AttackScale>();
            if (scale) scale.Restore();
            orig(slash);
            scale = AddEffect(slash.gameObject);
            scale.ScaleAnchor = true;
            scale.Capture();
        }

        internal static Vector3 Planar(Vector3 v, float factor)
        {
            return new Vector3(v.x * factor, v.y * factor, v.z);
        }

        private static string PrefabName(GameObject target)
        {
            const string suffix = "(Clone)";
            string name = target.name;
            return name.EndsWith(suffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - suffix.Length).TrimEnd() : name;
        }

        private static bool IsPooledAttack(GameObject target)
        {
            var name = PrefabName(target);
            return Array.IndexOf(PooledAttacks, name) >= 0 ||
                   (target.layer == 17 && (name == "Fireball" || name == "Fireball2 Spiral" ||
                    name.StartsWith("Grubberfly Beam", StringComparison.Ordinal))) ||
                   name.StartsWith("Spell Fluke", StringComparison.Ordinal);
        }

        private static bool IsCompanion(GameObject target)
        {
            return Array.IndexOf(CompanionNames, PrefabName(target)) >= 0;
        }

        private static AttackScale AddEffect(GameObject target)
        {
            var effect = target.GetComponent<AttackScale>();
            if (!effect) effect = target.AddComponent<AttackScale>();
            return effect;
        }

        private static GameObject OnPoolSpawn(GameObject target)
        {
            if (target && (IsPooledAttack(target) || IsCompanion(target)))
                AddEffect(target).Capture();
            return target;
        }

        private static bool IsKnightSource(GameObject source)
        {
            if (!source) return false;
            var hero = HeroController.instance;
            if (hero && (source == hero.gameObject || source.transform.IsChildOf(hero.transform))) return true;
            for (Transform t = source.transform; t; t = t.parent)
                if (t.GetComponent<AttackScale>() || IsCompanion(t.gameObject) || IsPooledAttack(t.gameObject)) return true;
            return false;
        }

        private static void ScaleDamage(On.HealthManager.orig_TakeDamage orig, HealthManager enemy, HitInstance hit)
        {
            float factor = Factor;
            if (factor != 1f && hit.DamageDealt > 0 && hit.Multiplier > 0 && IsKnightSource(hit.Source))
                hit.Multiplier = Mathf.Max(1f / hit.DamageDealt, hit.Multiplier * factor);
            orig(enemy, hit);
        }

        private static int ScaleExtraDamage(On.ExtraDamageable.orig_GetDamageOfType orig, ExtraDamageTypes type)
        {
            // The lingering charm clouds can hit enemies without HealthManager components as well.
            return Mathf.Max(1, Mathf.RoundToInt(orig(type) * Factor));
        }

        private System.Collections.IEnumerator SmokeCheck(HeroController hero)
        {
            yield return null;
            yield return null;
            var data = PlayerData.instance;
            var body = hero.GetComponent<BoxCollider2D>();
            var bench = GameObject.Find(FifthPantheonBench);
            if (GameManager.instance.sceneName != FifthPantheonScene || !bench || !data.atBench ||
                Vector2.Distance(hero.transform.position, bench.transform.position) > 2f)
                throw new InvalidOperationException("The Knight did not spawn seated on the fifth Pantheon bench.");
            if (data.health != StartingMasks || !body || !hurtbox || !knightSprite || !hurtbox.isTrigger || body.isTrigger)
                throw new InvalidOperationException("Godhome spawn or collider setup failed.");
            if (data.CurrentMaxHealth < 9) throw new InvalidOperationException("Higher tiers are unreachable by focusing.");

            var movementSize = body.size;
            var movementOffset = body.offset;
            var movementScale = hero.transform.localScale;
            var nativeSpriteScale = knightSprite.scale;
            var scream = hero.transform.Find("Spells/Scr Heads 2");
            var quake = hero.transform.Find("Spells/Q Slam 2");
            var screamScale = scream.GetComponent<AttackScale>();
            var quakeScale = quake.GetComponent<AttackScale>();
            var screamBase = scream.localScale;
            var quakeBase = quake.localScale;
            var fixedTrigger = heroBox.GetComponentInChildren<TerrainHazardTrigger>().GetComponent<BoxCollider2D>();
            for (int health = 1; health <= 9; health++)
            {
                data.health = health;
                data.healthBlue = 3;
                ApplyKnightScale();
                if (!Mathf.Approximately(Factor, profile.Combat[health - 1] / 100f) || hurtbox.size != hurtboxSize * Factor ||
                    body.size != movementSize || body.offset != movementOffset || hero.transform.localScale != movementScale ||
                    knightSprite.scale != nativeSpriteScale || fixedTrigger.size != hurtboxSize)
                    throw new InvalidOperationException("Tier " + health + " changed the terrain collision or combat scaling failed. " +
                        "Factor=" + Factor + " expected=" + profile.Combat[health - 1] + "%; hurtbox=" + hurtbox.size +
                        " expected=" + hurtboxSize * Factor + "; body=" + (body.size == movementSize && body.offset == movementOffset) +
                        "; root scale=" + (hero.transform.localScale == movementScale) + "; sprite scale=" + (knightSprite.scale == nativeSpriteScale) +
                        "; hazard trigger=" + (fixedTrigger.size == hurtboxSize));
                CheckMeshFooting();

                screamScale.Capture();
                quakeScale.Capture();
                if (scream.localScale != Planar(screamBase, Factor) || quake.localScale != Planar(quakeBase, Factor))
                    throw new InvalidOperationException("Spell collider scale did not update.");

                HitInstance captured = default(HitInstance);
                var hit = new HitInstance { Source = scream.GetChild(0).gameObject, DamageDealt = 20, Multiplier = 1f };
                ScaleDamage((_, result) => captured = result, null, hit);
                if (Mathf.RoundToInt(captured.DamageDealt * captured.Multiplier) != Mathf.RoundToInt(20 * Factor))
                    throw new InvalidOperationException("Damage scale did not update.");
            }

            data.health = 6;
            var assets = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var name in new[] { "Fireball2 Spiral", "Grimmball", "Weaverling" })
            {
                var prefab = Array.Find(assets, candidate => candidate.name == name && !candidate.scene.IsValid());
                if (!prefab) throw new InvalidOperationException("Missing combat prefab " + name);
                var spawned = ObjectPool.Spawn(prefab, hero.transform.position + new Vector3(30, 10, 0));
                var effect = spawned.GetComponent<AttackScale>();
                if (!effect) throw new InvalidOperationException("Missing combat scale on " + name);
                var scaled = spawned.transform.localScale;
                effect.Restore();
                if (scaled != Planar(spawned.transform.localScale, Factor))
                    throw new InvalidOperationException("Pooled object scale did not update for " + name);
                ObjectPool.Recycle(spawned);
            }

            data.health = 9;
            var benchFsm = FSMUtility.LocateFSM(bench, "Bench Control");
            benchFsm.SetState("Rest Burst");
            yield return null;
            yield return null;
            if (data.health != StartingMasks)
                throw new InvalidOperationException("The bench did not restore five white masks (state=" + benchFsm.ActiveStateName + ", masks=" + data.health + ").");

            var doors = UnityEngine.Object.FindObjectsOfType<BossSequenceDoor>();
            var door = Array.Find(doors, candidate => candidate.playerDataString == FifthPantheonKey);
            if (!door) throw new InvalidOperationException("The fifth Pantheon door was not found.");
            data.atBench = false;
            data.health = 9;
            data.bossReturnEntryGate = door.dreamReturnGate.name;
            BossSequenceController.SetupNewSequence(door.bossSequence, default(BossSequenceController.ChallengeBindings), door.playerDataString);
            var firstScene = door.bossSequence.GetSceneAt(0);
            var manager = GameManager.instance;
            manager.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = firstScene, EntryGateName = "door_dreamEnter", PreventCameraFadeOut = true
            });
            var deadline = Time.realtimeSinceStartup + 14f;
            while ((manager.sceneName != firstScene || !manager.HasFinishedEnteringScene || fifthEntryScene != null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            if (manager.sceneName != firstScene || !manager.HasFinishedEnteringScene || data.health != StartingMasks || Factor != 1f)
                throw new InvalidOperationException("The fifth Pantheon did not start at five masks: " + manager.sceneName + ", masks=" + data.health);
            CheckWhiteMaskHud(data);
            data.health = 8;
            ApplyKnightScale();
            yield return null;
            CheckMeshFooting();
            data.health = 2;
            ApplyKnightScale();
            yield return null;
            CheckMeshFooting();
            yield return MovementScale.SmokeCheck(hero);
            Log("Smoke passed: five-mask fifth Pantheon entry and HUD, anchored body and terrain colliders, combat scaling, bench restore, and scaled movement and dash travel.");
            Application.Quit();
        }

        private void CheckWhiteMaskHud(PlayerData data)
        {
            int fullCount = 0, emptyCount = 0;
            foreach (Transform mask in FindMaskRoot())
            {
                var display = FSMUtility.LocateFSM(mask.gameObject, "health_display");
                if (!display || display.FsmVariables.GetFsmInt("Health Number").Value > data.CurrentMaxHealth) continue;
                var full = display.FsmVariables.GetFsmGameObject("Idle Sprite").Value;
                var animator = mask.GetComponent<tk2dSpriteAnimator>();
                if (full && full.GetComponent<MeshRenderer>().enabled) fullCount++;
                if (mask.GetComponent<MeshRenderer>().enabled && animator && animator.CurrentClip != null && animator.CurrentClip.name.EndsWith("Health Empty")) emptyCount++;
            }
            if (fullCount != data.health || emptyCount != data.CurrentMaxHealth - data.health)
                throw new InvalidOperationException("HUD mismatch: " + fullCount + " filled and " + emptyCount + " empty with " + data.health + " real masks.");
            Log("HUD verified in first fight: " + fullCount + " filled, " + emptyCount + " empty.");
        }

        private void CheckMeshFooting()
        {
            var source = (Vector3[])NativeSpriteVertices.GetValue(knightSprite);
            var actual = knightMeshFilter.sharedMesh.vertices;
            if (actual.Length != source.Length || source.Length == 0) throw new InvalidOperationException("Missing Knight mesh.");
            var pivot = source[0].y;
            foreach (var vertex in source) pivot = Mathf.Min(pivot, vertex.y);
            for (int i = 0; i < source.Length; i++)
            {
                var expected = new Vector3(source[i].x * Factor, pivot + (source[i].y - pivot) * Factor, source[i].z);
                if ((actual[i] - expected).sqrMagnitude > .000001f)
                    throw new InvalidOperationException("The Knight's mesh did not maintain its ground anchor.");
            }
        }
    }

    public sealed class TerrainHazardTrigger : MonoBehaviour
    {
        internal HeroBox NativeBox;
    }

    public sealed class AttackScale : MonoBehaviour
    {
        private Vector3 original;
        private Vector3 applied;
        private Vector3 originalPosition;
        private Vector3 appliedPosition;
        private bool hasBase;
        internal bool ScaleAnchor;

        internal void Capture()
        {
            ReadNativeTransform();
            hasBase = true;
            Apply();
        }

        internal void Restore()
        {
            if (!hasBase) return;
            if (Same(transform.localScale, applied)) transform.localScale = original;
            if (ScaleAnchor && Same(transform.localPosition, appliedPosition)) transform.localPosition = originalPosition;
            hasBase = false;
        }

        private void LateUpdate()
        {
            ReadNativeTransform();
            hasBase = true;
            Apply();
        }

        private void ReadNativeTransform()
        {
            // FSMs can animate a single axis or flip facing on pooled projectiles.
            original = ReadNativeVector(transform.localScale, applied, original);
            if (ScaleAnchor) originalPosition = ReadNativeVector(transform.localPosition, appliedPosition, originalPosition);
        }

        private Vector3 ReadNativeVector(Vector3 current, Vector3 previous, Vector3 baseline)
        {
            return hasBase ? new Vector3(NativeAxis(current.x, previous.x, baseline.x), NativeAxis(current.y, previous.y, baseline.y), current.z) : current;
        }

        private void OnDisable() { Restore(); }

        private void Apply()
        {
            applied = MaskScaleMod.Planar(original, MaskScaleMod.Factor);
            if (!Same(transform.localScale, applied)) transform.localScale = applied;
            if (!ScaleAnchor) return;
            appliedPosition = MaskScaleMod.Planar(originalPosition, MaskScaleMod.Factor);
            if (!Same(transform.localPosition, appliedPosition)) transform.localPosition = appliedPosition;
        }

        private static float NativeAxis(float current, float previous, float baseline)
        {
            if (current == previous) return baseline;
            if (current == -previous) return -baseline;
            return current;
        }

        private static bool Same(Vector3 a, Vector3 b) { return a.x == b.x && a.y == b.y && a.z == b.z; }
    }
}
