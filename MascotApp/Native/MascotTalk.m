// 話しかける入力欄と、返事のふきだし(Mac版)。日本語入力をきちんと使えるように、Macの部品で作る。
// 座標はどれも、主画面の左下が原点のポイント
#import <Cocoa/Cocoa.h>

static NSColor *Ink(void) { return [NSColor colorWithSRGBRed:0.18 green:0.15 blue:0.17 alpha:1]; }
static NSColor *Paper(void) { return [NSColor colorWithSRGBRed:1 green:0.99 blue:0.97 alpha:1]; }
static NSColor *Line(void) { return [NSColor colorWithSRGBRed:0.35 green:0.30 blue:0.33 alpha:1]; }
static NSMutableArray<NSString *> *sent;
static void Submit(void);
static void Shut(void);
static void Focus(void);
// 声の聞き取り(Ear.swift)
extern void EarSetup(void (*tell)(int kind, const char *s));
extern void EarStart(const char *file, const char *names);
extern void EarStop(void);
extern void EarCancel(void);
static void Mic(void);

@interface MTPanel : NSPanel @end
@implementation MTPanel
- (BOOL)canBecomeKeyWindow { return !self.ignoresMouseEvents; }
- (void)cancelOperation:(id)sender { Shut(); }
// 欄を押したら、必ずここにキーボードをつなぐ
- (void)sendEvent:(NSEvent *)e {
    if (e.type == NSEventTypeLeftMouseDown && !self.isKeyWindow && self.canBecomeKeyWindow) Focus();
    [super sendEvent:e];
}
// 編集メニューがないアプリなので、貼り付けなどを自分で受ける
- (BOOL)performKeyEquivalent:(NSEvent *)e {
    if ((e.modifierFlags & NSEventModifierFlagDeviceIndependentFlagsMask & ~NSEventModifierFlagCapsLock) == NSEventModifierFlagCommand) {
        NSDictionary *keys = @{@"v": @"paste:", @"c": @"copy:", @"x": @"cut:", @"a": @"selectAll:", @"z": @"undo:"};
        NSString *s = keys[e.charactersIgnoringModifiers.lowercaseString];
        if (s && [NSApp sendAction:NSSelectorFromString(s) to:nil from:self]) return YES;
    }
    return [super performKeyEquivalent:e];
}
@end

@interface MTBack : NSView @property CGFloat radius; @end
@implementation MTBack
- (void)drawRect:(NSRect)r {
    NSBezierPath *p = [NSBezierPath bezierPathWithRoundedRect:NSInsetRect(self.bounds, 1.5, 1.5) xRadius:self.radius yRadius:self.radius];
    [Paper() setFill]; [p fill]; p.lineWidth = 2; [Line() setStroke]; [p stroke];
}
@end

@interface MTTarget : NSObject <NSTextFieldDelegate> @end
@implementation MTTarget
- (void)send:(id)s { Submit(); }
- (void)shut:(id)s { Shut(); }
- (void)mic:(id)s { Mic(); }
// 手で直し始めたら、聞くのをやめる(勝手に送らない)
- (void)controlTextDidChange:(NSNotification *)n { EarCancel(); }
@end

static MTPanel *ask, *say; static NSTextField *field, *words; static NSButton *mic; static CGFloat askW, askH; static BOOL hearing, listening; static NSString *hintText, *names = @""; static MTTarget *target;

static MTPanel *Make(CGFloat w, CGFloat h, CGFloat radius) {
    MTPanel *p = [[MTPanel alloc] initWithContentRect:NSMakeRect(0, 0, w, h) styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
    p.opaque = NO; p.backgroundColor = NSColor.clearColor; p.hasShadow = YES; p.hidesOnDeactivate = NO; p.releasedWhenClosed = NO;
    p.level = 102; p.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorFullScreenAuxiliary;
    p.appearance = [NSAppearance appearanceNamed:NSAppearanceNameAqua];
    MTBack *b = [[MTBack alloc] initWithFrame:NSMakeRect(0, 0, w, h)]; b.radius = radius; p.contentView = b;
    return p;
}
static NSButton *Button(NSString *title, NSRect r, SEL s) {
    NSButton *b = [NSButton buttonWithTitle:title target:target action:s];
    b.bezelStyle = NSBezelStyleRegularSquare; b.font = [NSFont systemFontOfSize:17 weight:NSFontWeightSemibold]; b.frame = r; b.focusRingType = NSFocusRingTypeNone;
    return b;
}
static void Submit(void) {
    if (hearing) { EarStop(); return; }      // 話している途中なら、最後まで聞き取ってから送る
    NSString *s = [field.stringValue stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet];
    if (s.length == 0) return;
    [sent addObject:s]; field.stringValue = @"";
}
static void Shut(void) { EarCancel(); [ask orderOut:nil]; }
/// 入力欄にキーボードをつなぐ。窓を透明にする部品(UniWindowController)は、体の窓がキーボードを失うたびに
/// 取り返す決まりなので、それを止めておく(止めないと、欄を開いても文字が打てない)
static void Focus(void) {
    Class c = NSClassFromString(@"LibUniWinC.LibUniWinC");
    if (c) [NSNotificationCenter.defaultCenter removeObserver:c name:NSWindowDidResignKeyNotification object:nil];
    else NSLog(@"[ask] LibUniWinC が見つからない");
    [NSApp activateIgnoringOtherApps:YES];
    [ask makeKeyAndOrderFront:nil];
    if (!field.currentEditor) [ask makeFirstResponder:field];
    // つながったかどうかだけを記録する(打った文字は残さない)
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, NSEC_PER_SEC / 2), dispatch_get_main_queue(), ^{
        if (ask.isVisible) NSLog(@"[ask] キーボード%d 前面%d 編集中%d", ask.isKeyWindow, NSApp.isActive, field.currentEditor != nil);
    });
}

static void Hint(NSString *s) { field.placeholderString = s; }
/// Ear.swift からの知らせ。0 様子、1 途中の文字、2 聞き終えた文、3 お知らせ
static void Heard(int kind, const char *c) {
    NSString *s = [NSString stringWithUTF8String:c] ?: @"";
    if (kind == 0) {
        hearing = [s isEqual:@"on"]; listening = ![s isEqual:@"off"];
        mic.attributedTitle = [[NSAttributedString alloc] initWithString:hearing ? @"止める" : [s isEqual:@"off"] ? @"話す" : @"…"
            attributes:@{NSFontAttributeName: mic.font, NSForegroundColorAttributeName: hearing ? [NSColor colorWithSRGBRed:0.78 green:0.12 blue:0.12 alpha:1] : NSColor.controlTextColor}];
        Hint([s isEqual:@"off"] ? hintText : hearing ? @"聞いているよ。話してね" : @"ちょっと待ってね…");
    } else if (kind == 3) {
        Hint(s);
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 4 * NSEC_PER_SEC), dispatch_get_main_queue(), ^{ if ([field.placeholderString isEqual:s]) Hint(hintText); });
    } else {
        field.stringValue = s; [field.currentEditor setSelectedRange:NSMakeRange(s.length, 0)];
        if (kind == 2) Submit();             // 話し終わったら、そのまま送る
    }
}
static void Mic(void) {
    if (hearing) { EarStop(); return; }
    field.stringValue = @"";
    const char *f = getenv("MASCOT_DEBUG") ? getenv("MASCOT_EAR") : NULL;     // 試すとき用。マイクの代わりに聞かせる音のファイル
    if (getenv("MASCOT_DEBUG") && !f) return;
    EarStart(f, names.UTF8String);
}
/// マイクで聞いているか(準備中も含む)
int MascotEarOn(void) { return listening; }
/// 聞き取りやすくする名前(1行に1つ)
void MascotEarNames(const char *s) { names = [NSString stringWithUTF8String:s]; }

static NSString *Written(void) { NSText *e = field.currentEditor; return (e ? e.string : field.stringValue) ?: @""; }
/// 書いた分だけ、欄を上へ広げる(変換中の字も入れて測る)。1行に入る間は今までの形で、入らなくなったら、ボタンを下の段にして幅いっぱいに書く。
/// 12行を超えたら、欄の中でスクロールする
static void Fit(void) {
    static NSString *last; static NSTextFieldCell *ruler; NSString *s = Written();
    if (last && [s isEqual:last]) return;
    last = [s copy];
    if (!ruler) { ruler = [[NSTextFieldCell alloc] initTextCell:@""]; ruler.font = field.font; ruler.wraps = YES; ruler.lineBreakMode = NSLineBreakByCharWrapping; }
    CGFloat one = askW - 18 - 204, wide = askW - 36;
    ruler.stringValue = @"あ"; CGFloat row = [ruler cellSizeForBounds:NSMakeRect(0, 0, wide, 9999)].height;
    ruler.stringValue = s; NSSize z = [ruler cellSizeForBounds:NSMakeRect(0, 0, 99999, 9999)];
    BOOL many = z.width > one - 6 || [s containsString:@"\n"];
    NSRect f = NSMakeRect(18, (askH - 28) / 2, one, 28); CGFloat h = askH;
    if (many) { CGFloat high = MIN(MAX([ruler cellSizeForBounds:NSMakeRect(0, 0, wide, 9999)].height, row * 2), row * 12); f = NSMakeRect(18, 54, wide, high); h = 54 + high + 14; }
    if (!NSEqualRects(f, field.frame)) {
        NSRect w = ask.frame; w.size.height = h; [ask setFrame:w display:NO];      // 下の端はそのまま
        field.frame = f; ask.contentView.needsDisplay = YES; [ask invalidateShadow];
    }
    NSText *e = field.currentEditor; if (e) [e scrollRangeToVisible:e.selectedRange];
}
double MascotAskHeight(void) { if (!ask) return 56; Fit(); return ask.frame.size.height; }

void MascotAskOpen(const char *hint, double w, double h) {
    if (!ask) {
        sent = [NSMutableArray new]; target = [MTTarget new];
        ask = Make(w, h, 16); askW = w; askH = h;
        field = [[NSTextField alloc] initWithFrame:NSMakeRect(18, (h - 28) / 2, w - 18 - 204, 28)];
        field.font = [NSFont systemFontOfSize:20]; field.textColor = Ink(); field.bordered = NO; field.drawsBackground = NO; field.focusRingType = NSFocusRingTypeNone;
        // 折り返して書ける欄。Enter は、折り返しても「送る」のまま
        field.usesSingleLineMode = NO; field.cell.wraps = YES; field.cell.scrollable = NO; field.lineBreakMode = NSLineBreakByCharWrapping; field.target = target; field.action = @selector(send:); field.delegate = target;
        ((NSTextFieldCell *)field.cell).sendsActionOnEndEditing = NO;
        [ask.contentView addSubview:field];
        mic = Button(@"話す", NSMakeRect(w - 192, (h - 36) / 2, 70, 36), @selector(mic:)); [ask.contentView addSubview:mic]; EarSetup(Heard);
        [ask.contentView addSubview:Button(@"送る", NSMakeRect(w - 118, (h - 36) / 2, 64, 36), @selector(send:))];
        [ask.contentView addSubview:Button(@"×", NSMakeRect(w - 50, (h - 36) / 2, 36, 36), @selector(shut:))];
    }
    hintText = [NSString stringWithUTF8String:hint]; if (!hearing) Hint(hintText);
    // 試すとき(MASCOT_DEBUG)は、使っている人のキーボードを横取りしない
    if (getenv("MASCOT_DEBUG") && !getenv("MASCOT_KEYS")) { [ask orderFrontRegardless]; return; }
    Focus();
}
int MascotAskIsOpen(void) { return ask.isVisible ? (ask.isKeyWindow ? 2 : 1) : 0; }
void MascotAskClose(void) { Shut(); }
/// 送られた文を1つ取り出す。なければ0、あれば長さ(バイト)
int MascotAskTake(char *to, int max) {
    if (sent.count == 0) return 0;
    NSData *d = [sent[0] dataUsingEncoding:NSUTF8StringEncoding]; [sent removeObjectAtIndex:0];
    int n = (int)MIN(d.length, (NSUInteger)max); memcpy(to, d.bytes, n); return n;
}
/// 試すとき用。欄に書いて、送るを押したのと同じにする
void MascotAskType(const char *s) { field.stringValue = [NSString stringWithUTF8String:s]; [field sendAction:field.action to:field.target]; }

/// ふきだしを出して、大きさを返す。空なら消す
void MascotSay(const char *s, double *w, double *h) {
    *w = *h = 0; NSString *t = [NSString stringWithUTF8String:s] ?: @"";
    if (t.length == 0) { [say orderOut:nil]; return; }
    if (!say) {
        say = Make(100, 50, 18); say.ignoresMouseEvents = YES;
        words = [NSTextField wrappingLabelWithString:@""]; words.font = [NSFont systemFontOfSize:20]; words.textColor = Ink(); words.selectable = NO;
        [say.contentView addSubview:words];
    }
    words.stringValue = t;
    NSSize z = [words.cell cellSizeForBounds:NSMakeRect(0, 0, 440, 640)];
    z.width = ceil(z.width) + 2; z.height = ceil(z.height);
    words.frame = NSMakeRect(20, 13, z.width, z.height);
    *w = z.width + 40; *h = z.height + 26;
    [say setContentSize:NSMakeSize(*w, *h)]; say.contentView.needsDisplay = YES;
    if (!say.isVisible) [say orderFrontRegardless];
}
void MascotTalkPlace(double ax, double ay, double sx, double sy) {
    if (ask.isVisible) [ask setFrameOrigin:NSMakePoint(ax, ay)];
    if (say.isVisible) [say setFrameOrigin:NSMakePoint(sx, sy)];
}

/// 調べるとき用。本物と同じクリックやキーを、自分のアプリの中だけに流す
/// click:窓 メニューを押したのと同じクリック、field 入力欄をクリック、key:文字 キーを打つ、state 今の様子を記録
void MascotAskDebug(const char *c) {
    NSString *v = [NSString stringWithUTF8String:c]; NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
    NSWindow *body = nil; for (NSWindow *w in NSApp.windows) if (w != ask && w != say && w.isVisible && w.frame.size.height > 200) body = w;
    void (^press)(NSWindow *, NSPoint) = ^(NSWindow *w, NSPoint p) {
        for (int i = 0; i < 2; i++) [NSApp postEvent:[NSEvent mouseEventWithType:i ? NSEventTypeLeftMouseUp : NSEventTypeLeftMouseDown location:p modifierFlags:0 timestamp:now windowNumber:w.windowNumber context:nil eventNumber:0 clickCount:1 pressure:1] atStart:NO];
    };
    if ([v isEqual:@"click"]) press(body, NSMakePoint(body.frame.size.width / 2, body.frame.size.height / 2));
    else if ([v isEqual:@"mic"]) [mic performClick:nil];
    else if ([v isEqual:@"field"]) press(ask, NSMakePoint(80, ask.frame.size.height / 2));
    else if ([v isEqual:@"edit"]) [ask makeFirstResponder:field];      // キーボードを取らずに、書ける状態にする
    else if ([v isEqual:@"enter"]) [field.currentEditor doCommandBySelector:@selector(insertNewline:)];
    else if ([v hasPrefix:@"mark:"]) { NSString *s = [v substringFromIndex:5]; [(NSTextView *)field.currentEditor setMarkedText:s selectedRange:NSMakeRange(s.length, 0) replacementRange:NSMakeRange(NSNotFound, 0)]; }
    else if ([v hasPrefix:@"put:"]) { NSString *s = [v substringFromIndex:4]; if (field.currentEditor) [(NSTextView *)field.currentEditor insertText:s replacementRange:NSMakeRange(NSNotFound, 0)]; else field.stringValue = s; }
    else if ([v hasPrefix:@"key:"]) {
        NSString *s = [v substringFromIndex:4]; NSDictionary *codes = @{@"a": @0, @"i": @34, @"k": @40, @"u": @32, @" ": @49, @"\r": @36};
        NSWindow *to = NSApp.keyWindow;
        for (int i = 0; i < 2; i++) [NSApp postEvent:[NSEvent keyEventWithType:i ? NSEventTypeKeyUp : NSEventTypeKeyDown location:NSZeroPoint modifierFlags:0 timestamp:now windowNumber:to.windowNumber context:nil characters:s charactersIgnoringModifiers:s isARepeat:NO keyCode:[codes[s] unsignedShortValue]] atStart:NO];
    }
    NSText *e = field.currentEditor; NSRunningApplication *f = NSWorkspace.sharedWorkspace.frontmostApplication;
    NSLog(@"[ask] %@ 開%d 前面%d(%d) キー窓=%@ 欄が編集中%d 文字[%@] 変換中%d", v, ask.isVisible, NSApp.isActive, f.processIdentifier == getpid(), NSApp.keyWindow == ask ? @"入力欄" : NSApp.keyWindow == body ? @"体" : NSApp.keyWindow ? @"ほか" : @"なし", e != nil, Written(), [e isKindOfClass:NSTextView.class] && ((NSTextView *)e).hasMarkedText);
}
