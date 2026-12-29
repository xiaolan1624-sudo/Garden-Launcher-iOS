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
        private static Type _tMonster;
        private static Type _tMeleeWeapon;
        private static Type _tPickaxe;

        private static ConstructorInfo _ctorVector2;
        private static FieldInfo _fVecX;
        private static FieldInfo _fVecY;
        private static FieldInfo _fRectX;
        private static FieldInfo _fRectY;
        private static FieldInfo _fRectW;
        private static FieldInfo _fRectH;

        private static FieldInfo _fLocCharacters;
        private static FieldInfo _fLocObjects;
        private static MethodInfo _mLocObjectsTryGet;
        private static FieldInfo _fLocResourceClumps;
        private static MethodInfo _mPathFinderWalkable;
        private static MethodInfo _mObjIsPassable;
        private static MethodInfo _mObjIsBreakableStone;
        private static PropertyInfo _pObjName;
        private static PropertyInfo _pObjQualifiedId;
        private static PropertyInfo _pClumpTile;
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
        private static FieldInfo _fCharSwimming;
        private static FieldInfo _fPlayerHealth;
        private static MethodInfo _mCharGetBoundingBox;
        private static MethodInfo _mCharFaceGeneralDirection;

        private static PropertyInfo _pInvCount;
        private static MethodInfo _mInvGetItem;

        private static FieldInfo _fGame1EventUp;
        private static PropertyInfo _pGame1CurrentEvent;
        private static MethodInfo _mEventCanUseTool;
        private static PropertyInfo _pGame1Player;

        private static PropertyInfo _pMonsterHealth;
        private static PropertyInfo _pNpcIsInvisible;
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
        private static FieldInfo _fWeaponType;
        private static FieldInfo _fToolEnchantments;

        private static readonly Dictionary<Type, PropertyInfo> _netValProps = new Dictionary<Type, PropertyInfo>(16);

        private static int _savedPrevSlot = -1;
        private static int _autoSwappedSlot = -1;
        private static int _restoreCooldownTicks;
        private static object _lastInspectMonster;
        private static long _lastInspectTickMs;

        private static Assembly ResolveStardewAssembly(object sampleLoc, object sampleWho)
        {
            try
            {
                if (sampleWho != null)
                {
                    Type t = sampleWho.GetType();
                    while (t != null)
                    {
                        if (t.FullName == "StardewValley.Farmer")
                            return t.Assembly;
                        t = t.BaseType;
                    }
                    return sampleWho.GetType().Assembly;
                }
                if (sampleLoc != null)
                {
                    Type t = sampleLoc.GetType();
                    while (t != null)
                    {
                        if (t.FullName == "StardewValley.GameLocation")
                            return t.Assembly;
                        t = t.BaseType;
                    }
                }
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i].GetType("StardewValley.Game1", false) != null)
                        return loaded[i];
                }
            }
            catch { }
            return null;
        }

        private static void EnsureCombatReflection(object sampleLoc, object sampleWho)
        {
            if (_combatInit) return;
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                const BindingFlags stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

                Assembly sdvAsm = ResolveStardewAssembly(sampleLoc, sampleWho);
                if (sdvAsm == null) return;

                _tMonster = sdvAsm.GetType("StardewValley.Monsters.Monster", false);
                _tMeleeWeapon = sdvAsm.GetType("StardewValley.Tools.MeleeWeapon", false);
                _tPickaxe = sdvAsm.GetType("StardewValley.Tools.Pickaxe", false);

                Type tInv = sdvAsm.GetType("StardewValley.Inventories.Inventory", false);
                if (tInv != null)
                {
                    _pInvCount = tInv.GetProperty("Count", any);
                    _mInvGetItem = tInv.GetMethod("get_Item", any, null, new Type[] { typeof(int) }, null);
                }

                Type tGame1 = sdvAsm.GetType("StardewValley.Game1", false);
                if (tGame1 != null)
                {
                    _fGame1EventUp = tGame1.GetField("eventUp", stat);
                    _pGame1CurrentEvent = tGame1.GetProperty("CurrentEvent", stat);
                    _pGame1Player = tGame1.GetProperty("player", stat);
                }
                Type tEvent = sdvAsm.GetType("StardewValley.Event", false);
                if (tEvent != null) _mEventCanUseTool = tEvent.GetMethod("canPlayerUseTool", any);

                Type tBaseLoc = sdvAsm.GetType("StardewValley.GameLocation", false);
                if (tBaseLoc != null)
                {
                    _fLocCharacters = tBaseLoc.GetField("characters", any);
                    _fLocObjects = tBaseLoc.GetField("objects", any);
                    _fLocResourceClumps = tBaseLoc.GetField("resourceClumps", any);
                }

                Type tPf = typeof(GardenZh).Assembly.GetType("SDVMobileControls.PathFinder", false);
                if (tPf != null)
                    _mPathFinderWalkable = tPf.GetMethod("IsTileWalkable", stat);

                Type tItem = sdvAsm.GetType("StardewValley.Item", false);
                if (tItem != null)
                    _pObjQualifiedId = tItem.GetProperty("QualifiedItemId", any);

                Type tObj = sdvAsm.GetType("StardewValley.Object", false);
                if (tObj != null)
                {
                    _mObjIsPassable = tObj.GetMethod("isPassable", any, null, Type.EmptyTypes, null);
                    _mObjIsBreakableStone = tObj.GetMethod("IsBreakableStone", any, null, Type.EmptyTypes, null);
                    _pObjName = tObj.GetProperty("Name", any);
                    if (_pObjQualifiedId == null) _pObjQualifiedId = tObj.GetProperty("QualifiedItemId", any);
                }

                Type tClump = sdvAsm.GetType("StardewValley.TerrainFeatures.ResourceClump", false);
                if (tClump != null)
                {
                    _pClumpTile = tClump.GetProperty("Tile", any);
                    _fClumpW = tClump.GetField("width", any);
                    _fClumpH = tClump.GetField("height", any);
                }

                Type tFarmer = sdvAsm.GetType("StardewValley.Farmer", false);
                Type tChar = sdvAsm.GetType("StardewValley.Character", false);
                Type tNpc = sdvAsm.GetType("StardewValley.NPC", false);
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
                    _fPlayerHealth = tFarmer.GetField("health", any);
                }
                if (tNpc != null)
                    _pNpcIsInvisible = tNpc.GetProperty("IsInvisible", any);

                if (tChar != null)
                {
                    _fCharSwimming = tChar.GetField("swimming", any);
                    _mCharGetBoundingBox = tChar.GetMethod("GetBoundingBox", any, null, Type.EmptyTypes, null);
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
                    _fWeaponType = _tMeleeWeapon.GetField("type", any);
                }
                Type tTool = sdvAsm.GetType("StardewValley.Tool", false);
                if (tTool != null) _fToolEnchantments = tTool.GetField("enchantments", any);

                _combatInit = _fLocCharacters != null && _pPlayerItems != null;
            }
            catch { }
        }

        private static int GetInventoryCount(object itemsObj)
        {
            if (itemsObj == null) return 0;
            try
            {
                if (_pInvCount == null)
                {
                    Type t = itemsObj.GetType();
                    _pInvCount = t.GetProperty("Count", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }
                if (_pInvCount != null)
                    return (int)_pInvCount.GetValue(itemsObj, null);
            }
            catch { }
            return 0;
        }

        private static object GetInventoryItem(object itemsObj, int index)
        {
            if (itemsObj == null || index < 0) return null;
            try
            {
                if (_mInvGetItem == null)
                {
                    Type t = itemsObj.GetType();
                    _mInvGetItem = t.GetMethod("get_Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(int) }, null);
                }
                if (_mInvGetItem != null)
                    return _mInvGetItem.Invoke(itemsObj, new object[] { index });
            }
            catch { }
            return null;
        }

        private static IEnumerable AsEnumerableOrDuck(object col)
        {
            if (col == null) return null;
            if (col is IEnumerable en) return en;
            try
            {
                MethodInfo getEnum = col.GetType().GetMethod("GetEnumerator", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (getEnum == null) return null;
                object enumerator = getEnum.Invoke(col, null);
                if (enumerator == null) return null;
                MethodInfo moveNext = enumerator.GetType().GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                PropertyInfo curProp = enumerator.GetType().GetProperty("Current", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (moveNext == null || curProp == null) return null;
                List<object> list = new List<object>();
                while ((bool)moveNext.Invoke(enumerator, null))
                    list.Add(curProp.GetValue(enumerator, null));
                return list;
            }
            catch { return null; }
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
                if (_pNpcIsInvisible != null && (bool)_pNpcIsInvisible.GetValue(m, null)) return 0;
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

        private static bool IsDaggerWeapon(object item)
        {
            return IsNonScytheWeapon(item) && ReadNetInt(_fWeaponType, item, 3) == 1;
        }

        private static bool WeaponHasEnchantment(object weapon, string enchClassName)
        {
            if (!IsNonScytheWeapon(weapon) || _fToolEnchantments == null || string.IsNullOrEmpty(enchClassName))
                return false;
            try
            {
                IEnumerable enchs = AsEnumerableOrDuck(_fToolEnchantments.GetValue(weapon));
                if (enchs != null)
                {
                    foreach (object e in enchs)
                        if (e != null && e.GetType().Name == enchClassName)
                            return true;
                }
            }
            catch { }
            return false;
        }

        private static string GetPreferredEnchantmentForMonster(object monster, out bool required)
        {
            required = false;
            if (monster == null) return null;
            string mName = monster.GetType().Name;
            if (IsArmoredBug(monster))
            {
                required = true;
                return "BugKillerEnchantment";
            }
            if (mName == "Ghost" || mName == "Skeleton" || mName == "Mummy" ||
                mName == "ShadowBrute" || mName == "ShadowShaman" || mName == "ShadowGirl" ||
                mName == "ShadowGuy" || mName == "Shooter")
            {
                return "CrusaderEnchantment";
            }
            if (mName == "Grub" || mName == "Fly" || mName == "Bug" || mName == "Leaper" || mName == "RockCrab")
            {
                return "BugKillerEnchantment";
            }
            if (mName == "GreenSlime")
            {
                return "SlimeSlayerEnchantment";
            }
            return null;
        }

        private static int FindFirstWeaponSlotInOrder(object who, string requiredEnch)
        {
            if (who == null || _pPlayerItems == null) return -1;
            try
            {
                object itemsObj = _pPlayerItems.GetValue(who, null);
                int count = GetInventoryCount(itemsObj);
                if (count <= 0) return -1;
                int maxItems = _pPlayerMaxItems != null ? (int)_pPlayerMaxItems.GetValue(who, null) : 12;
                int total = Math.Min(Math.Max(12, maxItems), count);
                for (int i = 0; i < total; i++)
                {
                    object item = GetInventoryItem(itemsObj, i);
                    if (!IsNonScytheWeapon(item)) continue;
                    if (string.IsNullOrEmpty(requiredEnch) || WeaponHasEnchantment(item, requiredEnch))
                        return i;
                }
            }
            catch { }
            return -1;
        }

        private static int ChooseWeaponSlotInOrder(object who, object curTool, int curIdx, object monster, out object chosenWeapon, out bool isSpecialSwap)
        {
            chosenWeapon = null;
            isSpecialSwap = false;
            if (who == null || _pPlayerItems == null) return -1;
            try
            {
                object itemsObj = _pPlayerItems.GetValue(who, null);
                int count = GetInventoryCount(itemsObj);
                if (count <= 0) return -1;

                bool required;
                string prefEnch = GetPreferredEnchantmentForMonster(monster, out required);

                // 1. Enchantment-counter / bonus damage weapon (keeps current if already matching; otherwise first matching slot in inventory order)
                if (!string.IsNullOrEmpty(prefEnch))
                {
                    if (IsNonScytheWeapon(curTool) && WeaponHasEnchantment(curTool, prefEnch))
                    {
                        chosenWeapon = curTool;
                        return curIdx;
                    }
                    int enchSlot = FindFirstWeaponSlotInOrder(who, prefEnch);
                    if (enchSlot >= 0)
                    {
                        chosenWeapon = GetInventoryItem(itemsObj, enchSlot);
                        isSpecialSwap = true;
                        return enchSlot;
                    }
                    if (required)
                        return -1;
                }

                // 2. Normal monster (or no matching enchantment in inventory):
                //    If currently holding a temporary auto-swapped weapon/pickaxe, restore the saved main weapon if valid.
                if (_savedPrevSlot >= 0 && curIdx == _autoSwappedSlot && _savedPrevSlot < count)
                {
                    object savedItem = GetInventoryItem(itemsObj, _savedPrevSlot);
                    if (IsNonScytheWeapon(savedItem))
                    {
                        chosenWeapon = savedItem;
                        return _savedPrevSlot;
                    }
                }

                // 3. Keep player's currently held weapon (sword / dagger / club)
                if (IsNonScytheWeapon(curTool))
                {
                    chosenWeapon = curTool;
                    return curIdx;
                }

                // 4. Otherwise pick the first non-scythe weapon in hotbar/inventory order (0..N-1)
                int firstSlot = FindFirstWeaponSlotInOrder(who, null);
                if (firstSlot >= 0)
                {
                    chosenWeapon = GetInventoryItem(itemsObj, firstSlot);
                    return firstSlot;
                }
            }
            catch { }
            return -1;
        }

        private static int FindPickaxeSlot(object who)
        {
            if (who == null || _pPlayerItems == null || _tPickaxe == null) return -1;
            try
            {
                object itemsObj = _pPlayerItems.GetValue(who, null);
                int count = GetInventoryCount(itemsObj);
                if (count <= 0) return -1;
                int maxItems = _pPlayerMaxItems != null ? (int)_pPlayerMaxItems.GetValue(who, null) : 12;
                int total = Math.Min(Math.Max(12, maxItems), count);
                for (int i = 0; i < total; i++)
                {
                    object item = GetInventoryItem(itemsObj, i);
                    if (item != null && _tPickaxe.IsInstanceOfType(item)) return i;
                }
            }
            catch { }
            return -1;
        }

        private static bool TryGetLocationObject(object loc, int tx, int ty, out object obj)
        {
            obj = null;
            if (loc == null || _fLocObjects == null || _ctorVector2 == null) return false;
            try
            {
                object objs = _fLocObjects.GetValue(loc);
                if (objs == null) return false;
                if (_mLocObjectsTryGet == null) _mLocObjectsTryGet = objs.GetType().GetMethod("TryGetValue");
                if (_mLocObjectsTryGet == null) return false;
                object vec = _ctorVector2.Invoke(new object[] { (float)tx, (float)ty });
                object[] args = new object[] { vec, null };
                if ((bool)_mLocObjectsTryGet.Invoke(objs, args) && args[1] != null)
                {
                    obj = args[1];
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool HasBreakableObstacleAt(object loc, int tx, int ty)
        {
            if (loc == null) return false;
            try
            {
                object obj;
                if (TryGetLocationObject(loc, tx, ty, out obj))
                {
                    if (_mObjIsBreakableStone != null && (bool)_mObjIsBreakableStone.Invoke(obj, null)) return true;
                    string nm = _pObjName != null ? (_pObjName.GetValue(obj, null) as string) : null;
                    if (nm == "Stone" || nm == "Barrel" || nm == "SupplyCrate") return true;
                    string qid = _pObjQualifiedId != null ? (_pObjQualifiedId.GetValue(obj, null) as string) : null;
                    if (qid == "(O)25" || qid == "(O)118" || qid == "(O)120" || qid == "(O)122" || qid == "(O)124") return true;
                    if (_mObjIsPassable != null && !(bool)_mObjIsPassable.Invoke(obj, null)) return true;
                }
                if (_fLocResourceClumps != null && _pClumpTile != null)
                {
                    IEnumerable clumps = AsEnumerableOrDuck(_fLocResourceClumps.GetValue(loc));
                    if (clumps != null)
                    {
                        foreach (object c in clumps)
                        {
                            if (c == null) continue;
                            object tv = _pClumpTile.GetValue(c, null);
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

        private static bool IsTileBlockedForCombat(object loc, object who, int tx, int ty)
        {
            if (loc == null) return false;
            try
            {
                if (_mPathFinderWalkable != null)
                    return !(bool)_mPathFinderWalkable.Invoke(null, new object[] { loc, tx, ty, who });

                object obj;
                if (TryGetLocationObject(loc, tx, ty, out obj))
                {
                    if (_mObjIsPassable != null && !(bool)_mObjIsPassable.Invoke(obj, null))
                        return true;
                }
                if (_fLocResourceClumps != null && _pClumpTile != null)
                {
                    IEnumerable clumps = AsEnumerableOrDuck(_fLocResourceClumps.GetValue(loc));
                    if (clumps != null)
                    {
                        foreach (object c in clumps)
                        {
                            if (c == null) continue;
                            object tv = _pClumpTile.GetValue(c, null);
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

        private static bool CanReachGroundMonster(object loc, object who, float pCx, float pCy, float mCx, float mCy)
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
                if (IsTileBlockedForCombat(loc, who, sx, sy))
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
                    if (IsTileBlockedForCombat(loc, who, nx, ny)) continue;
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
                        object itemsObj = _pPlayerItems != null ? _pPlayerItems.GetValue(who, null) : null;
                        int count = GetInventoryCount(itemsObj);
                        if (_savedPrevSlot >= 0 && _savedPrevSlot < count)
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
                if (ReadNetBool(_fCharSwimming, who, false)) return false;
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
                float maxDist = 162f;
                float bestDistSq = maxDist * maxDist;

                IEnumerable chars = _fLocCharacters != null ? AsEnumerableOrDuck(_fLocCharacters.GetValue(loc)) : null;
                if (chars == null)
                {
                    TryRestorePrevSlot(who);
                    return false;
                }

                int curIdx = _pPlayerCurrentToolIndex != null ? (int)_pPlayerCurrentToolIndex.GetValue(who, null) : -1;
                object curTool = _pPlayerCurrentTool != null ? _pPlayerCurrentTool.GetValue(who, null) : null;

                object bestTarget = null;
                int bestSlot = -1;
                bool bestIsSpecialSwap = false;
                float bestMcX = 0f, bestMcY = 0f;

                foreach (object c in chars)
                {
                    if (c == null || _tMonster == null || !_tMonster.IsInstanceOfType(c)) continue;
                    int kind = GetMonsterActionKind(c);
                    if (kind == 0) continue;

                    float mCx, mCy;
                    GetCenter(c, out mCx, out mCy);
                    float dx = mCx - pCx;
                    float dy = mCy - pCy;
                    float dSq = dx * dx + dy * dy;
                    if (dSq >= bestDistSq) continue;

                    int candSlot;
                    bool candSpecial = false;
                    bool glider = IsGliderMonster(c);
                    float candMaxDist;
                    if (kind == 2)
                    {
                        candMaxDist = 96f;
                        if (dSq > candMaxDist * candMaxDist) continue;
                        candSlot = FindPickaxeSlot(who);
                        if (candSlot < 0) continue;
                        candSpecial = true;
                    }
                    else
                    {
                        object candWeapon;
                        candSlot = ChooseWeaponSlotInOrder(who, curTool, curIdx, c, out candWeapon, out candSpecial);
                        if (candSlot < 0) continue;
                        if (IsDaggerWeapon(candWeapon))
                        {
                            candMaxDist = glider
                                ? (playerActivelyMovingAway ? 104f : 120f)
                                : (playerActivelyMovingAway ? 90f : 104f);
                        }
                        else
                        {
                            candMaxDist = glider
                                ? (playerActivelyMovingAway ? 136f : 160f)
                                : (playerActivelyMovingAway ? 114f : 138f);
                        }
                        if (dSq > candMaxDist * candMaxDist) continue;
                    }

                    if (!glider && !CanReachGroundMonster(loc, who, pCx, pCy, mCx, mCy))
                        continue;

                    bestDistSq = dSq;
                    bestTarget = c;
                    bestSlot = candSlot;
                    bestIsSpecialSwap = candSpecial;
                    bestMcX = mCx;
                    bestMcY = mCy;
                }

                if (bestTarget == null)
                {
                    TryRestorePrevSlot(who);
                    return false;
                }

                if (bestSlot >= 0 && bestSlot != curIdx && _pPlayerCurrentToolIndex != null)
                {
                    if (bestSlot == _savedPrevSlot && curIdx == _autoSwappedSlot)
                    {
                        _pPlayerCurrentToolIndex.SetValue(who, bestSlot, null);
                        _savedPrevSlot = -1;
                        _autoSwappedSlot = -1;
                        _restoreCooldownTicks = 0;
                    }
                    else
                    {
                        if (bestIsSpecialSwap && _savedPrevSlot < 0 && IsNonScytheWeapon(curTool))
                            _savedPrevSlot = curIdx;
                        _pPlayerCurrentToolIndex.SetValue(who, bestSlot, null);
                        if (_savedPrevSlot >= 0)
                        {
                            _autoSwappedSlot = bestSlot;
                            _restoreCooldownTicks = 28;
                        }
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

                cooldownFrames = 4;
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
                IEnumerable chars = _fLocCharacters != null ? AsEnumerableOrDuck(_fLocCharacters.GetValue(loc)) : null;
                if (chars == null) return null;

                int tileX = (int)Math.Floor(wx / 64f);
                int tileY = (int)Math.Floor(wy / 64f);
                bool tileHasBreakable = HasBreakableObstacleAt(loc, tileX, tileY);

                object who = _pGame1Player != null ? _pGame1Player.GetValue(null, null) : null;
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
                    if (IsArmoredBug(c) && FindFirstWeaponSlotInOrder(who, "BugKillerEnchantment") < 0) continue;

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
            object curTool = _pPlayerCurrentTool != null ? _pPlayerCurrentTool.GetValue(who, null) : null;
            int curIdx = _pPlayerCurrentToolIndex != null ? (int)_pPlayerCurrentToolIndex.GetValue(who, null) : -1;
            object chosenWeapon;
            bool isSpecial;
            return ChooseWeaponSlotInOrder(who, curTool, curIdx, target, out chosenWeapon, out isSpecial);
        }
    }
}
