// ============================================================================
// GARDEN LAUNCHER GLOBAL LOCALIZATION ENGINE (English + Vietnamese + 简体中文)
// Trilingual runtime switching with live UI reload (0 restart!)
// Language state: 0 = English (default), 1 = Vietnamese, 2 = Simplified Chinese
// Persisted as "en" / "vi" / "zh" in NSUserDefaults + Documents/.garden/sdv_lang.cfg
// (fully backward compatible: legacy "en"/"vi" values keep their meaning).
// Chinese strings live in a dictionary keyed by the English source string
// (LocalizationZh.inc, generated), so existing SDVL(en, vi) call sites gain
// Chinese automatically without touching ~945 call sites.
// ============================================================================
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <objc/runtime.h>

static NSString *const kSDVLangDefaultsKey         = @"sdv_launcher_lang_v2";
static NSString *const kSDVLangChosenDefaultsKey   = @"sdv_launcher_lang_chosen_v2";
static NSString *const kSDVLanguageDidChangeNotif  = @"SDVLauncherLanguageDidChangeNotification";

static volatile int32_t gSdvLangLoaded = 0;
static volatile int32_t gSdvLangIndex  = 0; // 0 = en, 1 = vi, 2 = zh

static int32_t sdvLangIndexForCode(NSString *code) {
    NSString *c = code.lowercaseString;
    if ([c isEqualToString:@"vi"]) return 1;
    if ([c isEqualToString:@"zh"] || [c isEqualToString:@"cn"] ||
        [c hasPrefix:@"zh-"] || [c hasPrefix:@"zh_"]) return 2;
    if ([c isEqualToString:@"en"]) return 0;
    return -1;
}

static NSString *sdvLangCodeForIndex(int32_t idx) {
    return idx == 1 ? @"vi" : (idx == 2 ? @"zh" : @"en");
}

static NSString *sdvLangConfigFilePath(void) {
    NSString *docs = [NSFileManager.defaultManager URLsForDirectory:NSDocumentDirectory inDomains:NSUserDomainMask].firstObject.path;
    if (!docs.length) return nil;
    return [[docs stringByAppendingPathComponent:@".garden"] stringByAppendingPathComponent:@"sdv_lang.cfg"];
}

static void sdvEnsureLangLoaded(void) {
    if (__atomic_load_n(&gSdvLangLoaded, __ATOMIC_ACQUIRE)) return;
    NSString *saved = [NSUserDefaults.standardUserDefaults stringForKey:kSDVLangDefaultsKey];
    if (!saved.length) {
        NSString *cfgPath = sdvLangConfigFilePath();
        if (cfgPath.length) {
            NSString *raw = [NSString stringWithContentsOfFile:cfgPath encoding:NSUTF8StringEncoding error:nil];
            saved = [raw stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet].lowercaseString;
            if (sdvLangIndexForCode(saved) >= 0) {
                saved = sdvLangCodeForIndex(sdvLangIndexForCode(saved));
                [NSUserDefaults.standardUserDefaults setObject:saved forKey:kSDVLangDefaultsKey];
                [NSUserDefaults.standardUserDefaults setBool:YES forKey:kSDVLangChosenDefaultsKey];
            }
        }
    }
    int32_t idx = sdvLangIndexForCode(saved);
    if (idx < 0) idx = 0;
    __atomic_store_n(&gSdvLangIndex, idx, __ATOMIC_RELEASE);
    __atomic_store_n(&gSdvLangLoaded, 1, __ATOMIC_RELEASE);
    if (sdvLangIndexForCode(saved) >= 0) {
        NSString *cfgPath = sdvLangConfigFilePath();
        if (cfgPath.length && ![NSFileManager.defaultManager fileExistsAtPath:cfgPath]) {
            NSString *dirPath = cfgPath.stringByDeletingLastPathComponent;
            [NSFileManager.defaultManager createDirectoryAtPath:dirPath withIntermediateDirectories:YES attributes:nil error:nil];
            [sdvLangCodeForIndex(idx) writeToFile:cfgPath atomically:YES encoding:NSUTF8StringEncoding error:nil];
        }
    }
}

static inline int32_t sdvLangIndex(void) {
    sdvEnsureLangLoaded();
    return __atomic_load_n(&gSdvLangIndex, __ATOMIC_ACQUIRE);
}

static inline BOOL sdvIsVietnamese(void) { return sdvLangIndex() == 1; }
static inline BOOL sdvIsChinese(void)    { return sdvLangIndex() == 2; }

static inline NSString *sdvCurrentLangCode(void) {
    return sdvLangCodeForIndex(sdvLangIndex());
}

// Chinese dictionary (English source -> 简体中文), generated into LocalizationZh.inc
#import "LocalizationZh.inc"

static NSDictionary<NSString *, NSString *> *sdvZhDict(void) {
    static NSDictionary<NSString *, NSString *> *dict = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ dict = sdvBuildZhDict(); });
    return dict;
}

static inline NSString *sdvZh(NSString *en) {
    if (!en.length) return en ?: @"";
    NSString *zh = sdvZhDict()[en];
    return zh.length ? zh : en;
}

static inline NSString *SDVL(NSString *en, NSString *vi) {
    int32_t idx = sdvLangIndex();
    if (idx == 2) return sdvZh(en ?: vi ?: @"");
    return idx == 1 ? (vi ?: en ?: @"") : (en ?: vi ?: @"");
}

static inline NSString *SDVL3(NSString *en, NSString *vi, NSString *zh) {
    int32_t idx = sdvLangIndex();
    if (idx == 2) return zh.length ? zh : sdvZh(en ?: vi ?: @"");
    return idx == 1 ? (vi ?: en ?: @"") : (en ?: vi ?: @"");
}

static BOOL sdvNeedsFirstLaunchLanguagePicker(void) {
    sdvEnsureLangLoaded();
    if ([NSUserDefaults.standardUserDefaults boolForKey:kSDVLangChosenDefaultsKey]) {
        return NO;
    }
    NSString *cfgPath = sdvLangConfigFilePath();
    if (cfgPath.length && [NSFileManager.defaultManager fileExistsAtPath:cfgPath]) {
        [NSUserDefaults.standardUserDefaults setBool:YES forKey:kSDVLangChosenDefaultsKey];
        return NO;
    }
    return YES;
}

static void sdvSetLauncherLanguage(NSString *langCode, BOOL markChosen) {
    int32_t idx = sdvLangIndexForCode(langCode);
    if (idx < 0) idx = 0;
    NSString *norm = sdvLangCodeForIndex(idx);
    __atomic_store_n(&gSdvLangIndex, idx, __ATOMIC_RELEASE);
    __atomic_store_n(&gSdvLangLoaded, 1, __ATOMIC_RELEASE);
    [NSUserDefaults.standardUserDefaults setObject:norm forKey:kSDVLangDefaultsKey];
    if (markChosen) {
        [NSUserDefaults.standardUserDefaults setBool:YES forKey:kSDVLangChosenDefaultsKey];
    }
    NSString *cfgPath = sdvLangConfigFilePath();
    if (cfgPath.length) {
        NSString *dirPath = cfgPath.stringByDeletingLastPathComponent;
        [NSFileManager.defaultManager createDirectoryAtPath:dirPath withIntermediateDirectories:YES attributes:nil error:nil];
        [norm writeToFile:cfgPath atomically:YES encoding:NSUTF8StringEncoding error:nil];
    }
    dispatch_async(dispatch_get_main_queue(), ^{
        [NSNotificationCenter.defaultCenter postNotificationName:kSDVLanguageDidChangeNotif object:nil userInfo:@{@"lang": norm}];
    });
}

// ============================================================================
// JIT guide screen Chinese layer
// The JIT build's main executable (scripts/jit/main_jit.m, SDVJitRequiredVC)
// picks English/Vietnamese from the system language and cannot be relinked
// here (its Mono static libs are not in the repo). This framework is linked
// into that executable too, so when the launcher language is Chinese (or no
// launcher language was chosen yet and the system language is Chinese), we
// translate the guide screen's labels/buttons at runtime via method
// swizzling on UILabel/UIButton text setters, matching exact source strings.
// English and Vietnamese paths are left completely untouched.
// ============================================================================
static BOOL sdvJitGuideWantsChinese(void) {
    NSString *saved = [NSUserDefaults.standardUserDefaults stringForKey:kSDVLangDefaultsKey];
    if (saved.length) return sdvLangIndexForCode(saved) == 2;
    NSString *cfgPath = sdvLangConfigFilePath();
    if (cfgPath.length) {
        NSString *raw = [NSString stringWithContentsOfFile:cfgPath encoding:NSUTF8StringEncoding error:nil];
        NSString *code = [raw stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet].lowercaseString;
        if (code.length) return sdvLangIndexForCode(code) == 2;
    }
    NSString *sys = NSLocale.preferredLanguages.firstObject.lowercaseString ?: @"";
    return [sys hasPrefix:@"zh"];
}

static NSDictionary<NSString *, NSString *> *sdvJitGuideZhMap(void) {
    static NSDictionary<NSString *, NSString *> *map = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        map = @{
            @"⚡ Garden JIT — iOS 26/27 TXM Requires universal.js":
                @"⚡ Garden JIT — iOS 26/27 TXM 需要 universal.js 脚本",
            @"⚡ Garden JIT — JIT Not Attached (StikDebug)":
                @"⚡ Garden JIT — JIT 未开启（StikDebug）",
            @"✅ Automatically configured universal.js in LiveContainer for iOS 26/27 TXM!\n\n1. Ensure LocalDevVPN (or StosVPN) is active.\n2. Close this screen and relaunch Garden JIT from LiveContainer (with \"Launch with JIT\" enabled).\n3. StikDebug will run universal.js and boot straight into ⚡ ARM64 JIT!":
                @"✅ 已自动为 iOS 26/27 TXM 在 LiveContainer 中配置好 universal.js 脚本！\n\n1. 确认 LocalDevVPN（或 StosVPN）已开启。\n2. 关闭此界面，在 LiveContainer 中重新打开 Garden JIT（需开启「Launch with JIT」）。\n3. StikDebug 会自动运行 universal.js，直接以 ⚡ ARM64 JIT 进入游戏！",
            @"iOS 26/27 TXM devices require universal.js when enabling JIT:\n\n1. Enable LocalDevVPN → LiveContainer → long-press Garden JIT → Settings.\n2. Enable \"Launch with JIT\" and select universal.js (already saved in Documents).\n3. Relaunch Garden JIT to boot with ⚡ ARM64 JIT.":
                @"iOS 26/27 TXM 设备开启 JIT 时需要 universal.js 脚本：\n\n1. 开启 LocalDevVPN → 打开 LiveContainer → 长按 Garden JIT → Settings（设置）。\n2. 开启「Launch with JIT」并选择 universal.js（已保存在 Documents 文件夹）。\n3. 重新打开 Garden JIT，即可使用 ⚡ ARM64 JIT 进入游戏。",
            @"iOS 26/27 TXM devices require StikDebug with the universal.js script:\n\n1. Enable LocalDevVPN (or StosVPN).\n2. Tap \"Enable JIT (StikDebug + universal.js)\" below.\n3. If prompted for a script, pick universal.js (saved in Files → Garden JIT).":
                @"iOS 26/27 TXM 设备需要通过 StikDebug 配合 universal.js 脚本开启 JIT：\n\n1. 开启 LocalDevVPN（或 StosVPN）。\n2. 点按下方「通过 StikDebug 开启 JIT（universal.js）」按钮。\n3. 如需手动选择脚本，请选 universal.js（已保存在「文件 → Garden JIT」）。",
            @"This build runs the real ARM64 Mono JIT engine and requires JIT via StikDebug / LiveContainer:\n\n1. Enable LocalDevVPN (or StosVPN).\n2. Tap the button below to launch via StikDebug (or enable \"Launch with JIT\" in LiveContainer).\n3. Relaunch Garden JIT — Stardew Valley will boot with ⚡ ARM64 JIT!":
                @"此版本运行真正的 ARM64 Mono JIT 引擎，需要通过 StikDebug / LiveContainer 开启 JIT：\n\n1. 开启 LocalDevVPN（或 StosVPN）。\n2. 点按下方按钮通过 StikDebug 启动（或在 LiveContainer 中开启「Launch with JIT」）。\n3. 重新打开 Garden JIT，星露谷物语将以 ⚡ ARM64 JIT 启动！",
            @"Enable JIT (StikDebug + universal.js)":
                @"通过 StikDebug 开启 JIT（universal.js）",
            @"Enable JIT via StikDebug":
                @"通过 StikDebug 开启 JIT",
            @"✅ JIT Attached! Reopen App to Launch":
                @"✅ JIT 已开启！重新打开应用进入游戏",
        };
    });
    return map;
}

static NSString *sdvJitGuideTranslate(NSString *text) {
    if (!text.length) return text;
    NSString *zh = sdvJitGuideZhMap()[text];
    return zh ?: text;
}

static void sdvInstallJitGuideZhLayer(void) {
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        if (!sdvJitGuideWantsChinese()) return;
        Method labelOrig = class_getInstanceMethod(UILabel.class, @selector(setText:));
        if (labelOrig) {
            IMP origImp = method_getImplementation(labelOrig);
            IMP newImp = imp_implementationWithBlock(^(UILabel *self_, NSString *text) {
                ((void (*)(id, SEL, NSString *))origImp)(self_, @selector(setText:), sdvJitGuideTranslate(text));
            });
            method_setImplementation(labelOrig, newImp);
        }
        Method btnOrig = class_getInstanceMethod(UIButton.class, @selector(setTitle:forState:));
        if (btnOrig) {
            IMP origImp = method_getImplementation(btnOrig);
            IMP newImp = imp_implementationWithBlock(^(UIButton *self_, NSString *title, UIControlState state) {
                ((void (*)(id, SEL, NSString *, UIControlState))origImp)(self_, @selector(setTitle:forState:), sdvJitGuideTranslate(title), state);
            });
            method_setImplementation(btnOrig, newImp);
        }
    });
}

__attribute__((constructor))
static void sdvLocalizationConstructor(void) {
    sdvInstallJitGuideZhLayer();
}
