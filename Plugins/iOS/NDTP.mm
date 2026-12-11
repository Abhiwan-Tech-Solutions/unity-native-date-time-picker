#import <UIKit/UIKit.h>

extern "C" void UnitySendMessage(const char*, const char*, const char*);

static void NDTPSend(NSString* s) { UnitySendMessage("NativeDateTimePicker", "OnNativeResult", s.UTF8String); }
static NSString* L(NSString* k) { return [[NSBundle bundleForClass:[UIApplication class]] localizedStringForKey:k value:k table:nil]; }

static NSCalendar* Cal() {
    NSCalendar* c = [NSCalendar calendarWithIdentifier:NSCalendarIdentifierGregorian];
    c.timeZone = [NSTimeZone localTimeZone];
    return c;
}
static NSDate* MakeDate(NSInteger y, NSInteger m, NSInteger d, NSInteger h, NSInteger mi) {
    NSDateComponents* c = [NSDateComponents new];
    c.year = y; c.month = m; c.day = d; c.hour = h; c.minute = mi;
    return [Cal() dateFromComponents:c];
}
static UIViewController* TopVC() {
    UIWindow* w = nil;
    for (UIScene* s in UIApplication.sharedApplication.connectedScenes) {
        if ([s isKindOfClass:[UIWindowScene class]] && s.activationState == UISceneActivationStateForegroundActive) {
            for (UIWindow* x in ((UIWindowScene*)s).windows) { if (x.isKeyWindow) { w = x; break; } }
        }
        if (w) break;
    }
    if (!w) w = UIApplication.sharedApplication.windows.firstObject;
    UIViewController* v = w.rootViewController;
    while (v.presentedViewController) v = v.presentedViewController;
    return v;
}

@interface NDTPViewController : UIViewController
@property (nonatomic, copy) NSString* reqId;
@property (nonatomic) BOOL isTime;
@property (nonatomic) NSInteger is24;
@property (nonatomic, strong) NSDate* initial;
@property (nonatomic, strong) NSDate* minDate;
@property (nonatomic, strong) NSDate* maxDate;
@end

@implementation NDTPViewController {
    UIDatePicker* _picker;
    BOOL _finished;
}

- (void)viewDidLoad {
    [super viewDidLoad];
    self.view.backgroundColor = [UIColor colorWithWhite:0 alpha:0.4];

    UIControl* dim = [UIControl new];
    dim.translatesAutoresizingMaskIntoConstraints = NO;
    [dim addTarget:self action:@selector(onCancel) forControlEvents:UIControlEventTouchUpInside];
    [self.view addSubview:dim];

    UIView* card = [UIView new];
    card.translatesAutoresizingMaskIntoConstraints = NO;
    card.backgroundColor = [UIColor systemBackgroundColor];
    card.layer.cornerRadius = 16;
    card.layer.maskedCorners = kCALayerMinXMinYCorner | kCALayerMaxXMinYCorner;
    [self.view addSubview:card];

    UIButton* cancel = [UIButton buttonWithType:UIButtonTypeSystem];
    cancel.translatesAutoresizingMaskIntoConstraints = NO;
    [cancel setTitle:L(@"Cancel") forState:UIControlStateNormal];
    [cancel addTarget:self action:@selector(onCancel) forControlEvents:UIControlEventTouchUpInside];
    [card addSubview:cancel];

    UIButton* done = [UIButton buttonWithType:UIButtonTypeSystem];
    done.translatesAutoresizingMaskIntoConstraints = NO;
    [done setTitle:L(@"Done") forState:UIControlStateNormal];
    done.titleLabel.font = [UIFont boldSystemFontOfSize:17];
    [done addTarget:self action:@selector(onDone) forControlEvents:UIControlEventTouchUpInside];
    [card addSubview:done];

    _picker = [UIDatePicker new];
    _picker.translatesAutoresizingMaskIntoConstraints = NO;
    _picker.datePickerMode = self.isTime ? UIDatePickerModeTime : UIDatePickerModeDate;
    if (@available(iOS 14.0, *)) {
        _picker.preferredDatePickerStyle = self.isTime ? UIDatePickerStyleWheels : UIDatePickerStyleInline;
    } else if (@available(iOS 13.4, *)) {
        _picker.preferredDatePickerStyle = UIDatePickerStyleWheels;
    }
    if (self.isTime && self.is24 >= 0)
        _picker.locale = [NSLocale localeWithLocaleIdentifier:(self.is24 == 1 ? @"en_GB" : @"en_US")];
    if (self.minDate) _picker.minimumDate = self.minDate;
    if (self.maxDate) _picker.maximumDate = self.maxDate;
    _picker.date = self.initial;
    [card addSubview:_picker];

    NSLayoutConstraint* full = [card.widthAnchor constraintEqualToAnchor:self.view.widthAnchor];
    full.priority = UILayoutPriorityDefaultHigh;
    [NSLayoutConstraint activateConstraints:@[
        full,
        [dim.topAnchor constraintEqualToAnchor:self.view.topAnchor],
        [dim.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor],
        [dim.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [dim.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
        [card.centerXAnchor constraintEqualToAnchor:self.view.centerXAnchor],
        [card.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor],
        [card.widthAnchor constraintLessThanOrEqualToConstant:480],
        [cancel.topAnchor constraintEqualToAnchor:card.topAnchor constant:8],
        [cancel.leadingAnchor constraintEqualToAnchor:card.leadingAnchor constant:16],
        [cancel.heightAnchor constraintEqualToConstant:44],
        [done.topAnchor constraintEqualToAnchor:card.topAnchor constant:8],
        [done.trailingAnchor constraintEqualToAnchor:card.trailingAnchor constant:-16],
        [done.heightAnchor constraintEqualToConstant:44],
        [_picker.topAnchor constraintEqualToAnchor:cancel.bottomAnchor constant:4],
        [_picker.leadingAnchor constraintEqualToAnchor:card.leadingAnchor constant:8],
        [_picker.trailingAnchor constraintEqualToAnchor:card.trailingAnchor constant:-8],
        [_picker.bottomAnchor constraintEqualToAnchor:self.view.safeAreaLayoutGuide.bottomAnchor constant:-8],
    ]];
}

- (void)onCancel {
    if (_finished) return; _finished = YES;
    [self dismissViewControllerAnimated:YES completion:nil];
    NDTPSend([NSString stringWithFormat:@"%@|cancel", self.reqId]);
}

- (void)onDone {
    if (_finished) return; _finished = YES;
    NSDateComponents* c = [Cal() components:(NSCalendarUnitYear | NSCalendarUnitMonth | NSCalendarUnitDay | NSCalendarUnitHour | NSCalendarUnitMinute)
                                   fromDate:_picker.date];
    [self dismissViewControllerAnimated:YES completion:nil];
    NDTPSend([NSString stringWithFormat:@"%@|ok|%ld|%ld|%ld|%ld|%ld", self.reqId,
              (long)c.year, (long)c.month, (long)c.day, (long)c.hour, (long)c.minute]);
}
@end

// csv: id|kind|y|m|d|h|mi|is24|hasMin|y|m|d|hasMax|y|m|d
extern "C" void _NDTP_Show(const char* csvC) {
    NSArray<NSString*>* a = [[NSString stringWithUTF8String:csvC] componentsSeparatedByString:@"|"];
    if (a.count < 16) { NDTPSend([NSString stringWithFormat:@"%@|error|bad arguments", a.count ? a[0] : @"0"]); return; }
    dispatch_async(dispatch_get_main_queue(), ^{
        NDTPViewController* vc = [NDTPViewController new];
        vc.reqId = a[0];
        vc.isTime = a[1].integerValue == 1;
        vc.initial = MakeDate(a[2].integerValue, a[3].integerValue, a[4].integerValue, a[5].integerValue, a[6].integerValue);
        vc.is24 = a[7].integerValue;
        if (a[8].integerValue == 1) {
            NSInteger mh = (vc.isTime && a.count >= 18) ? a[16].integerValue : 0;
            NSInteger mm = (vc.isTime && a.count >= 18) ? a[17].integerValue : 0;
            vc.minDate = MakeDate(a[9].integerValue, a[10].integerValue, a[11].integerValue, mh, mm);
        }
        if (a[12].integerValue == 1) vc.maxDate = MakeDate(a[13].integerValue, a[14].integerValue, a[15].integerValue, 23, 59);
        vc.modalPresentationStyle = UIModalPresentationOverFullScreen;
        vc.modalTransitionStyle = UIModalTransitionStyleCrossDissolve;
        UIViewController* top = TopVC();
        if (!top) { NDTPSend([NSString stringWithFormat:@"%@|error|no view controller", a[0]]); return; }
        [top presentViewController:vc animated:YES completion:nil];
    });
}
