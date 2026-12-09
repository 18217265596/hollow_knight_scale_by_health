using System;
using System.Collections;
using System.Reflection;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace GodhomeMaskScale
{
    internal sealed class MovementScale
    {
        private Rigidbody2D continuousBody;
        private CollisionDetectionMode2D originalDetection;
        private float? originalSpeedLimit;
        private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[16];
        private float jumpAscentFactor = 1f;
        private Rigidbody2D ascentBody;
        private float originalGravity;
        private float ascentGravity;

        private static int MovementTier
        {
            get
            {
                var data = PlayerData.instance;
                return data != null && data.bossRushMode ? Mathf.Clamp(data.health - 5, 0, 4) : 0;
            }
        }

        internal static float Factor { get { return 1f + .1f * MovementTier; } }
        private static float JumpFactor { get { return 1f + .2f * MovementTier; } }

        internal MovementScale()
        {
            On.HeroController.Move += ScaleMove;
            Modding.ModHooks.DashVectorHook += ScaleDashVelocity;
            On.HeroController.Jump += ScaleJump;
            On.HeroController.DoubleJump += ScaleDoubleJump;
            On.HeroController.FixedUpdate += ApplyPhysics;
            On.HeroController.OnDisable += RestorePhysicsOnDisable;
            On.HutongGames.PlayMaker.Actions.SetVelocity2d.DoSetVelocity += ScaleArtVelocity;
            Modding.ModHooks.HeroUpdateHook += RestoreSpeedLimit;
            Modding.ModHooks.HeroUpdateHook += RestoreGravity;
        }

        private void ScaleJump(On.HeroController.orig_Jump orig, HeroController hero)
        {
            jumpAscentFactor = hero.cState.swimming ? 1f : JumpFactor;
            orig(hero);
        }

        private void ScaleDoubleJump(On.HeroController.orig_DoubleJump orig, HeroController hero)
        {
            jumpAscentFactor = JumpFactor;
            orig(hero);
        }

        private bool IsJumpAscent(HeroController hero, Rigidbody2D body)
        {
            return body && body.velocity.y > 0f && !hero.cState.dashing && !hero.cState.superDashing &&
                !hero.cState.recoiling && !hero.cState.swimming;
        }

        private static void ScaleMove(On.HeroController.orig_Move orig, HeroController hero, float input)
        {
            float factor = Factor;
            if (factor == 1f) { orig(hero, input); return; }
            float walk = hero.WALK_SPEED;
            float run = hero.RUN_SPEED;
            float withCharm = hero.RUN_SPEED_CH;
            float withCharms = hero.RUN_SPEED_CH_COMBO;
            hero.WALK_SPEED = walk * factor;
            hero.RUN_SPEED = run * factor;
            hero.RUN_SPEED_CH = withCharm * factor;
            hero.RUN_SPEED_CH_COMBO = withCharms * factor;
            try { orig(hero, input); }
            finally
            {
                hero.WALK_SPEED = walk;
                hero.RUN_SPEED = run;
                hero.RUN_SPEED_CH = withCharm;
                hero.RUN_SPEED_CH_COMBO = withCharms;
            }
        }

        private static Vector2 ScaleDashVelocity(Vector2 velocity)
        {
            float factor = Factor;
            var hero = HeroController.instance;
            if (!hero || factor == 1f) return velocity;
            // The upward step correction on a horizontal dash is a terrain response.
            if (hero.dashingDown) velocity.y *= factor;
            else velocity.x *= factor;
            return velocity;
        }

        private void ApplyPhysics(On.HeroController.orig_FixedUpdate orig, HeroController hero)
        {
            RestoreSpeedLimit();
            RestoreGravity();
            var body = hero.GetComponent<Rigidbody2D>();
            if (jumpAscentFactor != 1f && IsJumpAscent(hero, body))
                body.velocity = new Vector2(body.velocity.x, body.velocity.y / jumpAscentFactor);
            else
                jumpAscentFactor = 1f;
            orig(hero);
            if (jumpAscentFactor != 1f && IsJumpAscent(hero, body))
            {
                // Run the native thresholds in native units and scale the displacement of this ascent step.
                body.velocity = new Vector2(body.velocity.x, body.velocity.y * jumpAscentFactor);
                ascentBody = body;
                originalGravity = body.gravityScale;
                ascentGravity = originalGravity * jumpAscentFactor;
                body.gravityScale = ascentGravity;
            }
            else
                jumpAscentFactor = 1f;
            if (Factor == 1f)
            {
                RestoreDetection();
                return;
            }
            KeepMovementContinuous(hero, true);
        }

        private void ScaleArtVelocity(On.HutongGames.PlayMaker.Actions.SetVelocity2d.orig_DoSetVelocity orig, SetVelocity2d action)
        {
            var hero = HeroController.instance;
            float factor = Factor;
            if (factor == 1f || !hero || action.Owner != hero.gameObject ||
                !UsesScaledArtVelocity(action.Fsm.Name, action.State.Name))
            {
                orig(action);
                return;
            }

            float x = action.x.Value;
            var vector = action.vector.Value;
            bool useX = !action.x.IsNone;
            bool useVector = !useX && !action.vector.IsNone;
            if (useX) action.x.Value = x * factor;
            else if (useVector) action.vector.Value = new Vector2(vector.x * factor, vector.y);
            try { orig(action); }
            finally
            {
                if (useX) action.x.Value = x;
                else if (useVector) action.vector.Value = vector;
            }
            KeepMovementContinuous(hero, false);
        }

        private static bool UsesScaledArtVelocity(string fsm, string state)
        {
            if (fsm == "Nail Arts") return state == "Dash Slash" || state == "DSlash Move End";
            return fsm == "Superdash" && (state == "Dash Start" || state == "Dashing" || state == "Cancelable" || state == "Enter Velocity");
        }

        private void KeepMovementContinuous(HeroController hero, bool sendWallEvent)
        {
            var body = hero.GetComponent<Rigidbody2D>();
            if (!body) return;
            if (continuousBody != body)
            {
                RestoreDetection();
                continuousBody = body;
                originalDetection = body.collisionDetectionMode;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            }
            if (Time.inFixedTimeStep) LimitTravelToTerrain(hero, body, sendWallEvent);
            float speed = body.velocity.magnitude;
            if (speed > Physics2D.maxTranslationSpeed)
            {
                if (!originalSpeedLimit.HasValue) originalSpeedLimit = Physics2D.maxTranslationSpeed;
                Physics2D.maxTranslationSpeed = speed + 1f;
            }
        }

        private void LimitTravelToTerrain(HeroController hero, Rigidbody2D body, bool sendWallEvent)
        {
            var collider = hero.GetComponent<BoxCollider2D>();
            if (!collider || !collider.enabled) return;
            var velocity = body.velocity;
            bool downwardDash = hero.cState.dashing && hero.dashingDown;
            float along = downwardDash ? velocity.y : velocity.x;
            float travel = Mathf.Abs(along) * Time.fixedDeltaTime;
            if (travel < collider.bounds.size.x) return;

            var direction = downwardDash ? Vector2.down : Vector2.right * Mathf.Sign(along);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(collider.gameObject.layer));
            float contactGap = Mathf.Max(.012f, Physics2D.defaultContactOffset * 1.5f);
            float limited = travel;
            int count = collider.Cast(direction, filter, sweepHits, travel);
            for (int i = 0; i < count; i++)
            {
                var hit = sweepHits[i];
                var terrain = hit.collider;
                if ((terrain.gameObject.layer != 8 && !terrain.CompareTag("HeroWalkable")) || Physics2D.GetIgnoreCollision(collider, terrain)) continue;
                var normal = hit.distance > 0f ? hit.normal : collider.Distance(terrain).normal;
                if (Vector2.Dot(normal, direction) >= -.5f) continue;
                if (terrain.usedByEffector)
                {
                    var platform = terrain.GetComponent<PlatformEffector2D>();
                    if (platform && platform.useOneWay && Vector2.Dot(normal, platform.transform.up) <= 0f) continue;
                }
                limited = Mathf.Min(limited, Mathf.Max(0f, hit.distance - contactGap));
            }
            if (limited == travel) return;
            float allowed = Mathf.Sign(along) * limited / Time.fixedDeltaTime;
            if (downwardDash) velocity.y = allowed;
            else velocity.x = allowed;
            body.velocity = velocity;
            if (sendWallEvent && !downwardDash && limited <= contactGap && hero.cState.superDashing && hero.superDash)
                hero.superDash.SendEvent("HIT WALL");
        }

        private void RestoreSpeedLimit()
        {
            if (!originalSpeedLimit.HasValue) return;
            Physics2D.maxTranslationSpeed = originalSpeedLimit.Value;
            originalSpeedLimit = null;
        }

        private void RestoreDetection()
        {
            if (continuousBody) continuousBody.collisionDetectionMode = originalDetection;
            continuousBody = null;
        }

        private void RestoreGravity()
        {
            if (ascentBody && ascentBody.gravityScale == ascentGravity) ascentBody.gravityScale = originalGravity;
            ascentBody = null;
        }

        private void RestorePhysicsOnDisable(On.HeroController.orig_OnDisable orig, HeroController hero)
        {
            RestoreSpeedLimit();
            RestoreDetection();
            RestoreGravity();
            jumpAscentFactor = 1f;
            orig(hero);
        }

        internal static IEnumerator SmokeCheck(HeroController hero)
        {
            var data = PlayerData.instance;
            var body = hero.GetComponent<Rigidbody2D>();
            var collider = hero.GetComponent<BoxCollider2D>();
            var baseSize = collider.size;
            var baseOffset = collider.offset;
            var motionFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            var move = typeof(HeroController).GetMethod("Move", motionFlags);
            var startDash = typeof(HeroController).GetMethod("HeroDash", motionFlags);
            var cancelDash = typeof(HeroController).GetMethod("CancelDash", motionFlags);
            hero.RegainControl();

            data.health = 5;
            move.Invoke(hero, new object[] { 1f });
            float runSpeed = body.velocity.x;
            if (runSpeed <= 0f) throw new InvalidOperationException("The native movement probe did not walk.");
            foreach (var health in new[] { 1, 4, 6, 7, 8, 9 })
            {
                data.health = health;
                move.Invoke(hero, new object[] { 1f });
                RequireRatio("running", body.velocity.x, runSpeed * Factor);
            }

            yield return CheckJumpHeights(hero, body, data, motionFlags);

            CheckArtVelocity(hero, FSMUtility.LocateFSM(hero.gameObject, "Nail Arts"), "Dash Slash", "X Velocity");
            CheckArtVelocity(hero, hero.superDash, "Dashing", "Current SD Speed");
            var trail = hero.transform.Find("Effects/SD Trail");
            var trailScale = trail.GetComponent<AttackScale>();
            trailScale.Restore();
            float nativeTrailWidth = trail.localScale.x;
            data.health = 6;
            trailScale.Capture();
            RequireRatio("crystal dash trail", trail.localScale.x, nativeTrailWidth * 2f);
            trailScale.Restore();

            float baseline = 0f;
            data.hasShadowDash = false;
            foreach (var health in new[] { 5, 1, 6, 7, 8, 9 })
            {
                data.health = health;
                float distance = 0f;
                yield return MeasureDash(hero, body, startDash, cancelDash, value => distance = value);
                if (health == 5) baseline = distance;
                RequireRatio("dash travel at " + health + " masks", distance, baseline * Factor);
                if (baseline < 1f) throw new InvalidOperationException("The native dash probe did not travel.");
                Debug.Log("[GodhomeSmoke] Dash at " + health + " masks: " + distance.ToString("F2"));
            }

            data.hasShadowDash = true;
            data.equippedCharm_16 = true;
            var shadowTimer = typeof(HeroController).GetField("shadowDashTimer", motionFlags);
            float normalSharp = 0f;
            data.health = 5;
            shadowTimer.SetValue(hero, 0f);
            yield return MeasureDash(hero, body, startDash, cancelDash, value => normalSharp = value);
            if (normalSharp <= baseline) throw new InvalidOperationException("Sharp Shadow did not use its native dash distance.");
            data.health = 9;
            shadowTimer.SetValue(hero, 0f);
            float giantSharp = 0f;
            yield return MeasureDash(hero, body, startDash, cancelDash, value => giantSharp = value);
            RequireRatio("Sharp Shadow dash travel", giantSharp, normalSharp * Factor);
            data.hasShadowDash = false;
            data.equippedCharm_16 = false;

            var wall = new GameObject("Godhome smoke-test wall");
            wall.layer = 8;
            wall.transform.position = new Vector3(254.5f, 250f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.35f, 70f);
            Physics2D.SyncTransforms();
            data.health = 9;
            float blocked = 0f;
            yield return MeasureDash(hero, body, startDash, cancelDash, value => blocked = value);
            if (blocked < 2f || blocked >= 4.5f || collider.size != baseSize || collider.offset != baseOffset)
                throw new InvalidOperationException("The original terrain collision did not stop the enlarged dash: " + blocked);
            body.position = new Vector2(250f, 250f);
            body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
            var crystalFsm = hero.superDash;
            crystalFsm.FsmVariables.GetFsmFloat("Current SD Speed").Value = 30f;
            crystalFsm.SetState("Dash Start");
            bool entered = hero.cState.superDashing;
            for (int i = 0; i < 16; i++) yield return new WaitForFixedUpdate();
            if (!entered || body.position.x < 252f || body.position.x >= 254.5f || hero.cState.superDashing)
                throw new InvalidOperationException("The native crystal dash did not stop at the wall: x=" + body.position.x + ", state=" + crystalFsm.ActiveStateName);
            UnityEngine.Object.Destroy(wall);
            Debug.Log("[GodhomeSmoke] Giant dash stopped by unchanged terrain collider at " + blocked.ToString("F2") + "; crystal dash stopped at the same wall.");
        }

        private static IEnumerator CheckJumpHeights(HeroController hero, Rigidbody2D body, PlayerData data, BindingFlags motionFlags)
        {
            hero.RegainControl();
            var jump = typeof(HeroController).GetMethod("HeroJump", motionFlags);
            var cancelJump = typeof(HeroController).GetMethod("CancelJump", motionFlags);
            On.HeroController.hook_JumpReleased holdJump = (orig, target) => { if (target != hero) orig(target); };
            On.HeroController.JumpReleased += holdJump;
            try
            {
                float baseHeight = 0f;
                foreach (var health in new[] { 5, 1, 6, 7, 8, 9 })
                {
                    cancelJump.Invoke(hero, null);
                    body.position = new Vector2(250f, 250f);
                    body.velocity = Vector2.zero;
                    body.bodyType = RigidbodyType2D.Dynamic;
                    hero.cState.onGround = true;
                    hero.AffectedByGravity(true);
                    data.health = health;
                    jump.Invoke(hero, null);
                    float peak = 0f;
                    for (int i = 0; i < 60; i++)
                    {
                        yield return new WaitForFixedUpdate();
                        peak = Mathf.Max(peak, body.position.y - 250f);
                        if (i > 2 && body.velocity.y <= 0f) break;
                    }
                    if (body.velocity.y > 0f) throw new InvalidOperationException("Jump never reached its apex, speed=" + body.velocity.y + ", body=" + body.bodyType + ", gravity=" + body.gravityScale + ", jumping=" + hero.cState.jumping + ", steps=" + hero.JUMP_STEPS);
                    if (health == 5) baseHeight = peak;
                    if (baseHeight < 1f) throw new InvalidOperationException("The native jump probe did not leave the ground.");
                    RequireRatio("jump height at " + health + " masks", peak, baseHeight * JumpFactor);
                    Debug.Log("[GodhomeSmoke] Jump at " + health + " masks: " + (peak / baseHeight).ToString("P1"));
                }
            }
            finally { On.HeroController.JumpReleased -= holdJump; }
        }

        private static IEnumerator MeasureDash(HeroController hero, Rigidbody2D body, MethodInfo startDash, MethodInfo cancelDash, Action<float> result)
        {
            cancelDash.Invoke(hero, null);
            body.position = new Vector2(250f, 250f);
            body.velocity = Vector2.zero;
            hero.FaceRight();
            Physics2D.SyncTransforms();
            startDash.Invoke(hero, null);
            for (int i = 0; i < 24 && hero.cState.dashing; i++) yield return new WaitForFixedUpdate();
            result(body.position.x - 250f);
        }

        private static void CheckArtVelocity(HeroController hero, PlayMakerFSM fsm, string stateName, string variable)
        {
            var state = fsm.Fsm.GetState(stateName);
            var action = Array.Find(state.Actions, value => value is SetVelocity2d && ((SetVelocity2d)value).x.Name == variable) as SetVelocity2d;
            if (action == null) throw new InvalidOperationException("Could not find native " + fsm.FsmName + " motion.");
            var method = typeof(SetVelocity2d).GetMethod("DoSetVelocity", BindingFlags.Instance | BindingFlags.NonPublic);
            var data = PlayerData.instance;
            var body = hero.GetComponent<Rigidbody2D>();
            var nativeSpeed = action.x.Value;
            action.Init(state);
            action.x.Value = 12f;
            foreach (var health in new[] { 2, 5, 6, 9 })
            {
                data.health = health;
                method.Invoke(action, null);
                RequireRatio(fsm.FsmName, body.velocity.x, 12f * Factor);
            }
            action.x.Value = nativeSpeed;
            body.velocity = Vector2.zero;
        }

        private static void RequireRatio(string action, float actual, float expected)
        {
            if (Mathf.Abs(actual - expected) > Mathf.Max(.02f, Mathf.Abs(expected) * .025f))
                throw new InvalidOperationException(action + " moved " + actual + " instead of " + expected);
        }
    }
}
