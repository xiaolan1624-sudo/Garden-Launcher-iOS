using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace SDVMobileControls
{
    internal static partial class GardenZh
    {
        private static bool _combatInit;
        private static Type _tVector2;
        private static Type _tPoint;
        private static Type _tXTileLocation;
        private static Type _tMonster;
        private static Type _tMeleeWeapon;
        private static Type _tPickaxe;

        private static ConstructorInfo _ctorVector2;
        private static ConstructorInfo _ctorPoint;
        private static ConstructorInfo _ctorXTileLocation;

        private static FieldInfo _fVecX;
        private static FieldInfo _fVecY;
        private static FieldInfo _fPtX;
        private static FieldInfo _fPtY;
        private static FieldInfo _fRectX;
        private static FieldInfo _fRectY;
        private static FieldInfo _fRectW;
        private static FieldInfo _fRectH;

        private static PropertyInfo _pLocCharacters;
        private static FieldInfo _fLocObjects;
        private static FieldInfo _fLocResourceClumps;
        private static MethodInfo _mLocIsTileLocationOpen;
        private static MethodInfo _mLocIsTilePassablePt;
        private static MethodInfo _mObjIsPassable;
        private static MethodInfo _mObjIsBreakableStone;
        private static PropertyInfo _pObjName;
        private static PropertyInfo _pObjQualifiedId;
        private static FieldInfo _fClumpTile;
        private static FieldInfo _fClumpW;
        private static FieldInfo _fClumpH;

        private static PropertyInfo _pPlayerItems;
        private static PropertyInfo _pPlayerMaxItems;
        private static PropertyInfo _pPlayerCurrentToolIndex;
        private static PropertyInfo _pPlayerCurrentTool;
        private static PropertyInfo _pPlayerActiveObject;
        private static PropertyInfo _pPlayerUsingTool;
        private static FieldInfo _fPlayerIsEating;
        private static MethodInfo _mPlayerIsRidingHorse;
        private static FieldInfo _fPlayerSwimming;
        private static FieldInfo _fPlayerHealth;
        private static PropertyInfo _pPlayerTilePoint;
        private static MethodInfo _mCharGetBoundingBox;
        private static MethodInfo _mCharFaceGeneralDirection;

        private static FieldInfo _fGame1EventUp;
        private static PropertyInfo _pGame1CurrentEvent;
        private static MethodInfo _mEventCanUseTool;
        private static PropertyInfo _pGame1Player;

        private static PropertyInfo _pMonsterHealth;
        private static PropertyInfo _pCharIsInvisible;
        private static MethodInfo _mMonsterIsInvincible;
        private static FieldInfo _fMonsterIsGlider;
        private static FieldInfo _fMummyReviveTimer;
        private static FieldInfo _fBugIsArmored;
        private static FieldInfo _fGrubPupating;
        private static FieldInfo _fLavaLurkState;
        private static PropertyInfo _pCharSprite;
        private static FieldInfo _fSpriteCurrentFrame;
        private static FieldInfo _fCrabShellGone;
        private static FieldInfo _fCrabIsStickBug;

        private static MethodInfo _mWeaponIsScythe;
        private static FieldInfo _fWeaponMinDmg;
        private static FieldInfo _fWeaponMaxDmg;
        private static FieldInfo _fToolEnchantments;
        private static MethodInfo _mEnchGetLevel;

        private static readonly Dictionary<Type, PropertyInfo> _netValProps = new Dictionary<Type, PropertyInfo>(16);

        private static int _savedPrevSlot = -1;
        private static int _autoSwappedSlot = -1;
        private static int _restoreCooldownTicks;
        private static object _lastInspectMonster;
        private static long _lastInspectTickMs;

        private static void EnsureCombatReflection(object sampleLoc, object sampleWho)
        {
            if (_combatInit) return;
            _combatInit = true;
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                const BindingFlags stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

                Assembly sdvAsm = sampleLoc != null ? sampleLoc.GetType().Assembly : (sampleWho != null ? sampleWho.GetType().Assembly : null);
                if (sdvAsm == null) return;

                _tMonster = sdvAsm.GetType("StardewValley.Monsters.Monster", false);
                _tMeleeWeapon = sdvAsm.GetType("StardewValley.Tools.MeleeWeapon", false);
                _tPickaxe = sdvAsm.GetType("StardewValley.Tools.Pickaxe", false);

                Type tGame1 = sdvAsm.GetType("StardewValley.Game1", false);
                if (tGame1 != null)
                {
                    _fGame1EventUp = tGame1.GetField("eventUp", stat);
                    _pGame1CurrentEvent = tGame1.GetProperty("CurrentEvent", stat);
                    _pGame1Player = tGame1.GetProperty("player", stat);
                }
                Type tEvent = sdvAsm.GetType("StardewValley.Event", false);
                if (tEvent != null) _mEventCanUseTool = tEvent.GetMethod("canPlayerUseTool", any);

                Type tLoc = sampleLoc != null ? sampleLoc.GetType() : sdvAsm.GetType("StardewValley.GameLocation", false);
                Type tBaseLoc = sdvAsm.GetType("StardewValley.GameLocation", false) ?? tLoc;
                if (tBaseLoc != null)
                {
                    _pLocCharacters = tBaseLoc.GetProperty("characters", any);
                    _fLocObjects = tBaseLoc.GetField("objects", any);
                    _fLocResourceClumps = tBaseLoc.GetField("resourceClumps", any);

                    MethodInfo[] locMethods = tBaseLoc.GetMethods(any);
                    for (int i = 0; i < locMethods.Length; i++)
                    {
                        MethodInfo mi = locMethods[i];
                        ParameterInfo[] ps = mi.GetParameters();
                        if (mi.Name == "isTileLocationOpen" && ps.Length == 1 && ps[0].ParameterType.Name == "Location")
                        {
                            _mLocIsTileLocationOpen = mi;
                            _tXTileLocation = ps[0].ParameterType;
                            _ctorXTileLocation = _tXTileLocation.GetConstructor(new Type[] { typeof(int), typeof(int) });
                        }
                        else if (mi.Name == "isTilePassable" && ps.Length == 1 && ps[0].ParameterType.Name == "Point")
                        {
                            _mLocIsTilePassablePt = mi;
                            _tPoint = ps[0].ParameterType;
                        }
                    }
                }

                Type tObj = sdvAsm.GetType("StardewValley.Object", false);
                if (tObj != null)
                {
                    _mObjIsPassable = tObj.GetMethod("isPassable", any, null, Type.EmptyTypes, null);
                    _mObjIsBreakableStone = tObj.GetMethod("IsBreakableStone", any, null, Type.EmptyTypes, null);
                    _pObjName = tObj.GetProperty("Name", any);
                    _pObjQualifiedId = tObj.GetProperty("QualifiedItemId", any);
                }

                Type tClump = sdvAsm.GetType("StardewValley.TerrainFeatures.ResourceClump", false);
                if (tClump != null)
                {
                    _fClumpTile = tClump.GetField("tile", any);
                    _fClumpW = tClump.GetField("width", any);
                    _fClumpH = tClump.GetField("height", any);
                }

                Type tFarmer = sdvAsm.GetType("StardewValley.Farmer", false);
                Type tChar = sdvAsm.GetType("StardewValley.Character", false);
                if (tFarmer != null)
                {
                    _pPlayerItems = tFarmer.GetProperty("Items", any);
                    _pPlayerMaxItems = tFarmer.GetProperty("MaxItems", any);
                    _pPlayerCurrentToolIndex = tFarmer.GetProperty("CurrentToolIndex", any);
                    _pPlayerCurrentTool = tFarmer.GetProperty("CurrentTool", any);
                    _pPlayerActiveObject = tFarmer.GetProperty("ActiveObject", any);
                    _pPlayerUsingTool = tFarmer.GetProperty("UsingTool", any);
                    _fPlayerIsEating = tFarmer.GetField("isEating", any);
                    _mPlayerIsRidingHorse = tFarmer.GetMethod("isRidingHorse", any, null, Type.EmptyTypes, null);
                    _fPlayerSwimming = tFarmer.GetField("swimming", any);
                    _fPlayerHealth = tFarmer.GetField("health", any);
                    _pPlayerTilePoint = tFarmer.GetProperty("TilePoint", any);
                }
                if (tChar != null)
                {
                    _mCharGetBoundingBox = tChar.GetMethod("GetBoundingBox", any, null, Type.EmptyTypes, null);
                    _pCharIsInvisible = tChar.GetProperty("IsInvisible", any);
                    _pCharSprite = tChar.GetProperty("Sprite", any);
                    MethodInfo[] cm = tChar.GetMethods(any);
                    for (int i = 0; i < cm.Length; i++)
                    {
                        if (cm[i].Name == "faceGeneralDirection")
                        {
                            ParameterInfo[] ps = cm[i].GetParameters();
                            if (ps.Length >= 1 && ps[0].ParameterType.Name == "Vector2")
                            {
                                _tVector2 = ps[0].ParameterType;
                                _ctorVector2 = _tVector2.GetConstructor(new Type[] { typeof(float), typeof(float) });
                                _fVecX = _tVector2.GetField("X", any);
                                _fVecY = _tVector2.GetField("Y", any);
                                if (ps.Length == 3) _mCharFaceGeneralDirection = cm[i];
                                else if (_mCharFaceGeneralDirection == null && ps.Length == 1) _mCharFaceGeneralDirection = cm[i];
                            }
                        }
                    }
                }

                if (_mCharGetBoundingBox != null)
                {
                    Type tRect = _mCharGetBoundingBox.ReturnType;
                    _fRectX = tRect.GetField("X", any);
                    _fRectY = tRect.GetField("Y", any);
                    _fRectW = tRect.GetField("Width", any);
                    _fRectH = tRect.GetField("Height", any);
                }

                if (_tPoint == null && _pPlayerTilePoint != null) _tPoint = _pPlayerTilePoint.PropertyType;
                if (_tPoint != null)
                {
                    _ctorPoint = _tPoint.GetConstructor(new Type[] { typeof(int), typeof(int) });
                    _fPtX = _tPoint.GetField("X", any);
                    _fPtY = _tPoint.GetField("Y", any);
                }

                if (_tMonster != null)
                {
                    _pMonsterHealth = _tMonster.GetProperty("Health", any);
                    _mMonsterIsInvincible = _tMonster.GetMethod("isInvincible", any, null, Type.EmptyTypes, null);
                    _fMonsterIsGlider = _tMonster.GetField("isGlider", any);
                }

                Type tMummy = sdvAsm.GetType("StardewValley.Monsters.Mummy", false);
                if (tMummy != null) _fMummyReviveTimer = tMummy.GetField("reviveTimer", any);

                Type tBug = sdvAsm.GetType("StardewValley.Monsters.Bug", false);
                if (tBug != null) _fBugIsArmored = tBug.GetField("isArmoredBug", any);

                Type tGrub = sdvAsm.GetType("StardewValley.Monsters.Grub", false);
                if (tGrub != null) _fGrubPupating = tGrub.GetField("pupating", any);

                Type tLava = sdvAsm.GetType("StardewValley.Monsters.LavaLurk", false);
                if (tLava != null) _fLavaLurkState = tLava.GetField("currentState", any);

                Type tSprite = sdvAsm.GetType("StardewValley.AnimatedSprite", false);
                if (tSprite != null) _fSpriteCurrentFrame = tSprite.GetField("currentFrame", any);

                Type tCrab = sdvAsm.GetType("StardewValley.Monsters.RockCrab", false);
                if (tCrab != null)
                {
                    _fCrabShellGone = tCrab.GetField("shellGone", any);
                    _fCrabIsStickBug = tCrab.GetField("isStickBug", any);
                }

                if (_tMeleeWeapon != null)
                {
                    _mWeaponIsScythe = _tMeleeWeapon.GetMethod("isScythe", any, null, Type.EmptyTypes, null);
                    _fWeaponMinDmg = _tMeleeWeapon.GetField("minDamage", any);
                    _fWeaponMaxDmg = _tMeleeWeapon.GetField("maxDamage", any);
                }
                Type tTool = sdvAsm.GetType("StardewValley.Tool", false);
                if (tTool != null) _fToolEnchantments = tTool.GetField("enchantments", any);

                Type tEnch = sdvAsm.GetType("StardewValley.Enchantments.BaseEnchantment", false);
                if (tEnch != null) _mEnchGetLevel = tEnch.GetMethod("GetLevel", any, null, Type.EmptyTypes, null);
            }
            catch { }
        }

        private static object ReadNetValue(object netObj)
        {
            if (netObj == null) return null;
            Type nt = netObj.GetType();
            PropertyInfo pi;
            if (!_netValProps.TryGetValue(nt, out pi))
            {
                pi = nt.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                _netValProps[nt] = pi;
            }
            return pi != null ? pi.GetValue(netObj, null) : null;
        }

        private static bool ReadNetBool(FieldInfo fi, object obj, bool fallback)
        {
            if (fi == null || obj == null) return fallback;
            try
            {
                object v = fi.GetValue(obj);
                if (v is bool b) return b;
                object nv = ReadNetValue(v);
                return nv is bool nb ? nb : fallback;
            }
            catch { return fallback; }
        }

        private static int ReadNetInt(FieldInfo fi, object obj, int fallback)
        {
            if (fi == null || obj == null) return fallback;
            try
            {
                object v = fi.GetValue(obj);
                if (v is int iv) return iv;
                if (v is Enum) return Convert.ToInt32(v);
                object nv = ReadNetValue(v);
                if (nv is int ni) return ni;
                if (nv is Enum) return Convert.ToInt32(nv);
                return fallback;
            }
            catch { return fallback; }
        }

        private static void GetCenter(object ch, out float cx, out float cy)
        {
            cx = 0f; cy = 0f;
            try
            {
                if (_mCharGetBoundingBox == null || ch == null) return;
                object r = _mCharGetBoundingBox.Invoke(ch, null);
                int x = (int)_fRectX.GetValue(r);
                int y = (int)_fRectY.GetValue(r);
                int w = (int)_fRectW.GetValue(r);
                int h = (int)_fRectH.GetValue(r);
                cx = x + w * 0.5f;
                cy = y + h * 0.5f;
            }
            catch { }
        }

        private static int GetMonsterActionKind(object m)
        {
            // Returns: 0 = unattackable/ignore, 1 = normal/combat target, 2 = shelled RockCrab (needs Pickaxe)
            if (m == null) return 0;
            try
            {
                if (_pMonsterHealth != null && (int)_pMonsterHealth.GetValue(m, null) <= 0) return 0;
                if (_pCharIsInvisible != null && (bool)_pCharIsInvisible.GetValue(m, null)) return 0;
                if (_mMonsterIsInvincible != null && (bool)_mMonsterIsInvincible.Invoke(m, null)) return 0;

                string tn = m.GetType().Name;
                if (tn == "Spiker") return 0;
                if (tn == "Mummy")
                {
                    if (ReadNetInt(_fMummyReviveTimer, m, 0) > 0) return 0;
                }
                else if (tn == "Grub")
                {
                    if (ReadNetBool(_fGrubPupating, m, false)) return 0;
                }
                else if (tn == "LavaLurk")
                {
                    if (ReadNetInt(_fLavaLurkState, m, 1) == 0) return 0;
                }
                else if (tn == "Duggy")
                {
                    if (_pCharSprite != null && _fSpriteCurrentFrame != null)
                    {
                        object sp = _pCharSprite.GetValue(m, null);
                        if (sp != null && (int)_fSpriteCurrentFrame.GetValue(sp) == 0) return 0;
                    }
                }
                else if (tn == "RockCrab")
                {
                    bool shellGone = ReadNetBool(_fCrabShellGone, m, false);
                    bool isStick = ReadNetBool(_fCrabIsStickBug, m, false);
                    if (!shellGone && !isStick && _pCharSprite != null && _fSpriteCurrentFrame != null)
                    {
                        object sp = _pCharSprite.GetValue(m, null);
                        if (sp != null && ((int)_fSpriteCurrentFrame.GetValue(sp) % 4) == 0)
                            return 2;
                    }
                }
                return 1;
            }
            catch { return 1; }
        }

        private static bool IsArmoredBug(object m)
        {
            return m != null && m.GetType().Name == "Bug" && ReadNetBool(_fBugIsArmored, m, false);
        }

        private static bool IsGliderMonster(object m)
        {
            return ReadNetBool(_fMonsterIsGlider, m, false);
        }

        private static bool IsNonScytheWeapon(object item)
        {
            if (item == null || _tMeleeWeapon == null || !_tMeleeWeapon.IsInstanceOfType(item)) return false;
            try { return _mWeaponIsScythe == null || !(bool)_mWeaponIsScythe.Invoke(item, null); }
            catch { return false; }
        }

        private static float ScoreWeaponForMonster(object weapon, object monster, out bool hasBugKiller, out bool hasCrusader)
        {
            hasBugKiller = false;
            hasCrusader = false;
            if (!IsNonScytheWeapon(weapon)) return -1f;

            int minD = ReadNetInt(_fWeaponMinDmg, weapon, 1);
            int maxD = ReadNetInt(_fWeaponMaxDmg, weapon, 1);
            float baseDmg = Math.Max(1, minD + maxD);
            float mult = 1.0f;

            string mName = monster != null ? monster.GetType().Name : string.Empty;
            if (_fToolEnchantments != null)
            {
                try
                {
                    if (_fToolEnchantments.GetValue(weapon) is IEnumerable enchs)
                    {
                        foreach (object e in enchs)
                        {
                            if (e == null) continue;
                            string en = e.GetType().Name;
                            if (en == "BugKillerEnchantment")
                            {
                                hasBugKiller = true;
                                if (mName == "Grub" || mName == "Fly" || mName == "Bug" || mName == "Leaper" || mName == "RockCrab")
                                    mult *= 2.0f;
                            }
                            else if (en == "CrusaderEnchantment")
                            {
                                hasCrusader = true;
                                if (mName == "Ghost" || mName == "Skeleton" || mName == "Mummy" ||
                                    mName == "ShadowBrute" || mName == "ShadowShaman" || mName == "ShadowGirl" ||
                                    mName == "ShadowGuy" || mName == "Shooter")
                                {
                                    mult *= 1.5f;
                                }
                            }
                            else if (en == "SlimeSlayerEnchantment")
                            {
                                if (mName == "GreenSlime")
                                {
                                    int lvl = 1;
                                    try { if (_mEnchGetLevel != null) lvl = Math.Max(1, (int)_mEnchGetLevel.Invoke(e, null)); } catch { }
                                    mult *= (1.0f + 0.33f * lvl);
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            float score = baseDmg * mult;
            if (mName == "Mummy" && hasCrusader) score += 100000f;
            if (IsArmoredBug(monster) && !hasBugKiller) return -1f;
            return score;
        }

        private static bool HasAnyBugKillerWeapon(object who)
        {
            if (who == null || _pPlayerItems == null) return false;
            try
            {
                IList items = _pPlayerItems.GetValue(who, null) as IList;
                if (items == null) return false;
                int maxItems = _pPlayerMaxItems != null ? (int)_pPlayerMaxItems.GetValue(who, null) : 12;
                int total = Math.Min(Math.Max(12, maxItems), items.Count);
                for (int i = 0; i < total; i++)
                {
                    object item = items[i];
                    if (!IsNonScytheWeapon(item) || _fToolEnchantments == null) continue;
                    if (_fToolEnchantments.GetValue(item) is IEnumerable enchs)
                    {
                        foreach (object e in enchs)
                            if (e != null && e.GetType().Name == "BugKillerEnchantment") return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static int FindBestWeaponSlotForMonster(object who, object monster)
        {
            if (who == null || _pPlayerItems == null) return -1;
            try
            {
                IList items = _pPlayerItems.GetValue(who, null) as IList;
                if (items == null) return -1;
                int maxItems = _pPlayerMaxItems != null ? (int)_pPlayerMaxItems.GetValue(who, null) : 12;
                int total = Math.Min(Math.Max(12, maxItems), items.Count);
                int bestSlot = -1;
                float bestScore = -1f;
                for (int i = 0; i < total; i++)
                {
                    bool bk, cr;
                    float sc = ScoreWeaponForMonster(items[i], monster, out bk, out cr);
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        bestSlot = i;
                    }
                }
                return bestSlot;
            }
            catch { return -1; }
        }

        private static int FindPickaxeSlot(object who)
        {
            if (who == null || _pPlayerItems == null || _tPickaxe == null) return -1;
            try
            {
                IList items = _pPlayerItems.GetValue(who, null) as IList;
                if (items == null) return -1;
                int maxItems = _pPlayerMaxItems != null ? (int)_pPlayerMaxItems.GetValue(who, null) : 12;
                int total = Math.Min(Math.Max(12, maxItems), items.Count);
                int row1 = Math.Min(12, total);
                for (int i = 0; i < row1; i++) if (items[i] != null && _tPickaxe.IsInstanceOfType(items[i])) return i;
                for (int i = row1; i < total; i++) if (items[i] != null && _tPickaxe.IsInstanceOfType(items[i])) return i;
            }
            catch { }
            return -1;
        }

        private static bool HasBreakableObstacleAt(object loc, int tx, int ty)
        {
            if (loc == null) return false;
            try
            {
                if (_fLocObjects != null && _ctorVector2 != null)
                {
                    object objs = _fLocObjects.GetValue(loc);
                    if (objs != null)
                    {
                        object vec = _ctorVector2.Invoke(new object[] { (float)tx, (float)ty });
                        MethodInfo tryGet = objs.GetType().GetMethod("TryGetValue");
                        if (tryGet != null)
                        {
                            object[] args = new object[] { vec, null };
                            if ((bool)tryGet.Invoke(objs, args) && args[1] != null)
                            {
                                object obj = args[1];
                                if (_mObjIsBreakableStone != null && (bool)_mObjIsBreakableStone.Invoke(obj, null)) return true;
                                string nm = _pObjName != null ? (_pObjName.GetValue(obj, null) as string) : null;
                                if (nm == "Stone" || nm == "Barrel" || nm == "SupplyCrate") return true;
                                string qid = _pObjQualifiedId != null ? (_pObjQualifiedId.GetValue(obj, null) as string) : null;
                                if (qid == "(O)25" || qid == "(O)118" || qid == "(O)120" || qid == "(O)122" || qid == "(O)124") return true;
                                if (_mObjIsPassable != null && !(bool)_mObjIsPassable.Invoke(obj, null)) return true;
                            }
                        }
                    }
                }
                if (_fLocResourceClumps != null)
                {
                    if (_fLocResourceClumps.GetValue(loc) is IEnumerable clumps)
                    {
                        foreach (object c in clumps)
                        {
                            if (c == null) continue;
                            object tv = ReadNetValue(_fClumpTile.GetValue(c));
                            if (tv == null) continue;
                            int cx = (int)(float)_fVecX.GetValue(tv);
                            int cy = (int)(float)_fVecY.GetValue(tv);
                            int cw = ReadNetInt(_fClumpW, c, 1);
                            int ch = ReadNetInt(_fClumpH, c, 1);
                            if (tx >= cx && tx < cx + cw && ty >= cy && ty < cy + ch) return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool IsTileBlockedForCombat(object loc, int tx, int ty)
        {
            if (loc == null) return false;
            try
            {
                if (_fLocObjects != null && _ctorVector2 != null)
                {
                    object objs = _fLocObjects.GetValue(loc);
                    if (objs != null)
                    {
                        object vec = _ctorVector2.Invoke(new object[] { (float)tx, (float)ty });
                        MethodInfo tryGet = objs.GetType().GetMethod("TryGetValue");
                        if (tryGet != null)
                        {
                            object[] args = new object[] { vec, null };
                            if ((bool)tryGet.Invoke(objs, args) && args[1] != null)
                            {
                                if (_mObjIsPassable != null && !(bool)_mObjIsPassable.Invoke(args[1], null))
                                    return true;
                            }
                        }
                    }
                }
                if (_fLocResourceClumps != null)
                {
                    if (_fLocResourceClumps.GetValue(loc) is IEnumerable clumps)
                    {
                        foreach (object c in clumps)
                        {
                            if (c == null) continue;
                            object tv = ReadNetValue(_fClumpTile.GetValue(c));
                            if (tv == null) continue;
                            int cx = (int)(float)_fVecX.GetValue(tv);
                            int cy = (int)(float)_fVecY.GetValue(tv);
                            int cw = ReadNetInt(_fClumpW, c, 1);
                            int ch = ReadNetInt(_fClumpH, c, 1);
                            if (tx >= cx && tx < cx + cw && ty >= cy && ty < cy + ch) return true;
                        }
                    }
                }
                if (_mLocIsTilePassablePt != null && _ctorPoint != null)
                {
                    object pt = _ctorPoint.Invoke(new object[] { tx, ty });
                    if (!(bool)_mLocIsTilePassablePt.Invoke(loc, new object[] { pt }))
                        return true;
                }
                if (_mLocIsTileLocationOpen != null && _ctorXTileLocation != null)
                {
                    object xloc = _ctorXTileLocation.Invoke(new object[] { tx, ty });
                    if (!(bool)_mLocIsTileLocationOpen.Invoke(loc, new object[] { xloc }))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static bool CanReachGroundMonster(object loc, float pCx, float pCy, float mCx, float mCy)
        {
            int px = (int)Math.Floor(pCx / 64f);
            int py = (int)Math.Floor(pCy / 64f);
            int mx = (int)Math.Floor(mCx / 64f);
            int my = (int)Math.Floor(mCy / 64f);
            if (px == mx && py == my) return true;

            bool losClear = true;
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 6f;
                int sx = (int)Math.Floor((pCx + (mCx - pCx) * t) / 64f);
                int sy = (int)Math.Floor((pCy + (mCy - pCy) * t) / 64f);
                if ((sx == px && sy == py) || (sx == mx && sy == my)) continue;
                if (IsTileBlockedForCombat(loc, sx, sy))
                {
                    losClear = false;
                    break;
                }
            }
            if (losClear) return true;

            // Lightweight local 2-step BFS around player tile to allow corner-peeking while rejecting walled-off monsters
            Queue<int> qx = new Queue<int>();
            Queue<int> qy = new Queue<int>();
            Queue<int> qd = new Queue<int>();
            HashSet<long> vis = new HashSet<long>();
            qx.Enqueue(px); qy.Enqueue(py); qd.Enqueue(0);
            vis.Add((((long)px) << 32) | (uint)py);

            int[] dx = new int[] { 1, -1, 0, 0 };
            int[] dy = new int[] { 0, 0, 1, -1 };

            while (qx.Count > 0)
            {
                int cx = qx.Dequeue();
                int cy = qy.Dequeue();
                int cd = qd.Dequeue();

                if (Math.Abs(cx - mx) + Math.Abs(cy - my) <= 1)
                    return true;
                if (cd >= 2) continue;

                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + dx[k];
                    int ny = cy + dy[k];
                    long key = (((long)nx) << 32) | (uint)ny;
                    if (vis.Contains(key)) continue;
                    vis.Add(key);
                    if (nx == mx && ny == my) return true;
                    if (IsTileBlockedForCombat(loc, nx, ny)) continue;
                    qx.Enqueue(nx); qy.Enqueue(ny); qd.Enqueue(cd + 1);
                }
            }
            return false;
        }

        private static bool IsDeliberateCombatUtility(object who)
        {
            if (who == null) return false;
            try
            {
                object tool = _pPlayerCurrentTool != null ? _pPlayerCurrentTool.GetValue(who, null) : null;
                if (tool != null)
                {
                    string tn = tool.GetType().Name;
                    if (tn == "Slingshot" || tn == "Wand") return true;
                }
                object obj = _pPlayerActiveObject != null ? _pPlayerActiveObject.GetValue(who, null) : null;
                if (obj == null) return false;

                PropertyInfo pEd = obj.GetType().GetProperty("Edibility");
                if (pEd != null && (int)pEd.GetValue(obj, null) > 0) return true;

                string qid = _pObjQualifiedId != null ? (_pObjQualifiedId.GetValue(obj, null) as string ?? string.Empty) : string.Empty;
                if (qid == "(O)286" || qid == "(O)287" || qid == "(O)288" || qid == "(BC)71" ||
                    qid == "(O)688" || qid == "(O)689" || qid == "(O)690" || qid == "(O)261" || qid == "(O)886")
                    return true;

                string nm = _pObjName != null ? (_pObjName.GetValue(obj, null) as string ?? string.Empty) : string.Empty;
                if (nm.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nm.IndexOf("Warp Totem", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nm.Equals("Staircase", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
            return false;
        }

        private static void TryRestorePrevSlot(object who)
        {
            if (_savedPrevSlot < 0 || who == null || _pPlayerCurrentToolIndex == null) return;
            try
            {
                int cur = (int)_pPlayerCurrentToolIndex.GetValue(who, null);
                if (cur != _autoSwappedSlot)
                {
                    _savedPrevSlot = -1;
                    _autoSwappedSlot = -1;
                    _restoreCooldownTicks = 0;
                    return;
                }
                bool usingTool = _pPlayerUsingTool != null && (bool)_pPlayerUsingTool.GetValue(who, null);
                bool eating = _fPlayerIsEating != null && (bool)_fPlayerIsEating.GetValue(who);
                if (usingTool || eating)
                {
                    _restoreCooldownTicks = 28;
                    return;
                }
                if (_restoreCooldownTicks > 0)
                {
                    _restoreCooldownTicks--;
                    if (_restoreCooldownTicks == 0)
                    {
                        IList items = _pPlayerItems != null ? (_pPlayerItems.GetValue(who, null) as IList) : null;
                        if (items != null && _savedPrevSlot >= 0 && _savedPrevSlot < items.Count)
                            _pPlayerCurrentToolIndex.SetValue(who, _savedPrevSlot, null);
                        _savedPrevSlot = -1;
                        _autoSwappedSlot = -1;
                    }
                }
            }
            catch { }
        }

        public static bool TryAutoAttackSmart(object loc, object who, bool playerActivelyMovingAway, ref int cooldownFrames)
        {
            EnsureCombatReflection(loc, who);

            if (_savedPrevSlot >= 0 && who != null && _pPlayerCurrentToolIndex != null)
            {
                try
                {
                    if ((int)_pPlayerCurrentToolIndex.GetValue(who, null) != _autoSwappedSlot)
                    {
                        _savedPrevSlot = -1;
                        _autoSwappedSlot = -1;
                        _restoreCooldownTicks = 0;
                    }
                }
                catch { }
            }

            if (cooldownFrames > 0)
            {
                cooldownFrames--;
                return false;
            }
            if (loc == null || who == null) return false;

            try
            {
                if (_pPlayerUsingTool != null && (bool)_pPlayerUsingTool.GetValue(who, null)) return false;
                if (_fPlayerIsEating != null && (bool)_fPlayerIsEating.GetValue(who)) return false;
                if (_mPlayerIsRidingHorse != null && (bool)_mPlayerIsRidingHorse.Invoke(who, null)) return false;
                if (ReadNetBool(_fPlayerSwimming, who, false)) return false;
                if (_fPlayerHealth != null && (int)_fPlayerHealth.GetValue(who) <= 0) return false;

                if (_fGame1EventUp != null && (bool)_fGame1EventUp.GetValue(null))
                {
                    object ev = _pGame1CurrentEvent != null ? _pGame1CurrentEvent.GetValue(null, null) : null;
                    if (ev == null || _mEventCanUseTool == null || !(bool)_mEventCanUseTool.Invoke(ev, null))
                        return false;
                }
                if (IsDeliberateCombatUtility(who)) return false;

                float pCx, pCy;
                GetCenter(who, out pCx, out pCy);
                float maxDist = playerActivelyMovingAway ? 92f : 122f;
                float bestDistSq = maxDist * maxDist;

                IEnumerable chars = _pLocCharacters != null ? (_pLocCharacters.GetValue(loc, null) as IEnumerable) : null;
                if (chars == null)
                {
                    TryRestorePrevSlot(who);
                    return false;
                }

                bool hasBk = HasAnyBugKillerWeapon(who);
                object bestTarget = null;
                int bestKind = 0;
                float bestMcX = 0f, bestMcY = 0f;

                foreach (object c in chars)
                {
                    if (c == null || _tMonster == null || !_tMonster.IsInstanceOfType(c)) continue;
                    int kind = GetMonsterActionKind(c);
                    if (kind == 0) continue;
                    if (IsArmoredBug(c) && !hasBk) continue;

                    float mCx, mCy;
                    GetCenter(c, out mCx, out mCy);
                    float dx = mCx - pCx;
                    float dy = mCy - pCy;
                    float dSq = dx * dx + dy * dy;
                    if (dSq >= bestDistSq) continue;

                    if (kind == 2 && dSq > 92f * 92f) continue;
                    if (!IsGliderMonster(c) && !CanReachGroundMonster(loc, pCx, pCy, mCx, mCy))
                        continue;

                    bestDistSq = dSq;
                    bestTarget = c;
                    bestKind = kind;
                    bestMcX = mCx;
                    bestMcY = mCy;
                }

                if (bestTarget == null)
                {
                    TryRestorePrevSlot(who);
                    return false;
                }

                int curIdx = _pPlayerCurrentToolIndex != null ? (int)_pPlayerCurrentToolIndex.GetValue(who, null) : -1;
                object curTool = _pPlayerCurrentTool != null ? _pPlayerCurrentTool.GetValue(who, null) : null;
                int chosenSlot = -1;

                if (bestKind == 2)
                {
                    chosenSlot = FindPickaxeSlot(who);
                    if (chosenSlot < 0)
                    {
                        TryRestorePrevSlot(who);
                        return false;
                    }
                }
                else
                {
                    int bestWeaponSlot = FindBestWeaponSlotForMonster(who, bestTarget);
                    if (bestWeaponSlot < 0)
                    {
                        TryRestorePrevSlot(who);
                        return false;
                    }

                    bool curBk, curCr;
                    float curScore = ScoreWeaponForMonster(curTool, bestTarget, out curBk, out curCr);
                    IList items = _pPlayerItems != null ? (_pPlayerItems.GetValue(who, null) as IList) : null;
                    object bestItem = (items != null && bestWeaponSlot < items.Count) ? items[bestWeaponSlot] : null;
                    bool bestBk, bestCr;
                    float bestScore = ScoreWeaponForMonster(bestItem, bestTarget, out bestBk, out bestCr);

                    if (curScore >= 0f && bestScore <= curScore + 1f)
                    {
                        // Current weapon is already optimal; check if we should restore saved main weapon for normal monsters
                        if (_savedPrevSlot >= 0 && curIdx == _autoSwappedSlot && items != null && _savedPrevSlot < items.Count)
                        {
                            bool prevBk, prevCr;
                            float prevScore = ScoreWeaponForMonster(items[_savedPrevSlot], bestTarget, out prevBk, out prevCr);
                            if (prevScore >= curScore - 1f)
                            {
                                chosenSlot = _savedPrevSlot;
                                _savedPrevSlot = -1;
                                _autoSwappedSlot = -1;
                                _restoreCooldownTicks = 0;
                            }
                            else
                            {
                                chosenSlot = curIdx;
                                _restoreCooldownTicks = 28;
                            }
                        }
                        else
                        {
                            chosenSlot = curIdx;
                        }
                    }
                    else
                    {
                        chosenSlot = bestWeaponSlot;
                    }
                }

                if (chosenSlot >= 0 && chosenSlot != curIdx && _pPlayerCurrentToolIndex != null)
                {
                    if (_savedPrevSlot < 0 && IsNonScytheWeapon(curTool))
                        _savedPrevSlot = curIdx;
                    _pPlayerCurrentToolIndex.SetValue(who, chosenSlot, null);
                    if (_savedPrevSlot >= 0)
                    {
                        _autoSwappedSlot = chosenSlot;
                        _restoreCooldownTicks = 28;
                    }
                }
                else if (_savedPrevSlot >= 0 && curIdx == _autoSwappedSlot)
                {
                    _restoreCooldownTicks = 28;
                }

                if (_mCharFaceGeneralDirection != null && _ctorVector2 != null)
                {
                    object targetVec = _ctorVector2.Invoke(new object[] { bestMcX, bestMcY });
                    ParameterInfo[] ps = _mCharFaceGeneralDirection.GetParameters();
                    if (ps.Length == 3)
                        _mCharFaceGeneralDirection.Invoke(who, new object[] { targetVec, 0, false });
                    else
                        _mCharFaceGeneralDirection.Invoke(who, new object[] { targetVec });
                }

                cooldownFrames = 13;
                return true;
            }
            catch { return false; }
        }

        public static object FindMonsterNearSmart(object loc, float wx, float wy, float maxDist)
        {
            if (loc == null) return null;
            EnsureCombatReflection(loc, null);
            try
            {
                IEnumerable chars = _pLocCharacters != null ? (_pLocCharacters.GetValue(loc, null) as IEnumerable) : null;
                if (chars == null) return null;

                int tileX = (int)Math.Floor(wx / 64f);
                int tileY = (int)Math.Floor(wy / 64f);
                bool tileHasBreakable = HasBreakableObstacleAt(loc, tileX, tileY);

                object who = _pGame1Player != null ? _pGame1Player.GetValue(null, null) : null;
                bool hasBk = HasAnyBugKillerWeapon(who);
                float pCx = 0f, pCy = 0f;
                float distToTileSq = float.MaxValue;
                if (who != null)
                {
                    GetCenter(who, out pCx, out pCy);
                    float dxT = wx - pCx;
                    float dyT = wy - pCy;
                    distToTileSq = dxT * dxT + dyT * dyT;
                }

                object best = null;
                float bestDistSq = maxDist * maxDist;

                foreach (object c in chars)
                {
                    if (c == null || _tMonster == null || !_tMonster.IsInstanceOfType(c)) continue;
                    int kind = GetMonsterActionKind(c);
                    if (kind == 0) continue;
                    if (IsArmoredBug(c) && !hasBk) continue;

                    float mCx, mCy;
                    GetCenter(c, out mCx, out mCy);
                    float dx = mCx - wx;
                    float dy = mCy - wy;
                    float dSq = dx * dx + dy * dy;
                    if (dSq >= bestDistSq) continue;

                    if (tileHasBreakable && !IsGliderMonster(c) && dSq > 38f * 38f && who != null)
                    {
                        float pdx = mCx - pCx;
                        float pdy = mCy - pCy;
                        if (pdx * pdx + pdy * pdy > distToTileSq + 16f * 16f)
                            continue;
                    }

                    bestDistSq = dSq;
                    best = c;
                }

                _lastInspectMonster = best;
                _lastInspectTickMs = Environment.TickCount64;
                return best;
            }
            catch { return null; }
        }

        public static int FindBestWeaponSlotSmart(object who)
        {
            if (who == null) return -1;
            EnsureCombatReflection(null, who);
            object target = (Environment.TickCount64 - _lastInspectTickMs <= 50) ? _lastInspectMonster : null;
            if (target != null && GetMonsterActionKind(target) == 2)
            {
                int pSlot = FindPickaxeSlot(who);
                if (pSlot >= 0) return pSlot;
            }
            return FindBestWeaponSlotForMonster(who, target);
        }
    }
}
