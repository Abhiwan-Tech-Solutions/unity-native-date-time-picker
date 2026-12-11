#import <Cocoa/Cocoa.h>

typedef void (*NDTPCallback)(const char*);
static NDTPCallback gCb = NULL;
static void Send(NSString* s) { if (gCb) gCb(s.UTF8String); }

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

extern "C" {

void NDTP_SetCallback(NDTPCallback cb) { gCb = cb; }

// csv: id|kind|y|m|d|h|mi|is24|hasMin|y|m|d|hasMax|y|m|d
void NDTP_Show(const char* csvC) {
    NSArray<NSString*>* a = [[NSString stringWithUTF8String:csvC] componentsSeparatedByString:@"|"];
    if (a.count < 16) { Send([NSString stringWithFormat:@"%@|error|bad arguments", a.count ? a[0] : @"0"]); return; }

    dispatch_async(dispatch_get_main_queue(), ^{
        NSString* reqId = a[0];
        BOOL isTime = a[1].integerValue == 1;
        NSInteger is24 = a[7].integerValue;

        NSDatePicker* p = [[NSDatePicker alloc] initWithFrame:NSMakeRect(0, 0, 200, 200)];
        p.datePickerStyle = NSDatePickerStyleClockAndCalendar;
        p.datePickerElements = isTime ? NSDatePickerElementFlagHourMinute : NSDatePickerElementFlagYearMonthDay;
        p.timeZone = [NSTimeZone localTimeZone];
        if (isTime && is24 >= 0)
            p.locale = [NSLocale localeWithLocaleIdentifier:(is24 == 1 ? @"en_GB" : @"en_US")];
        p.dateValue = MakeDate(a[2].integerValue, a[3].integerValue, a[4].integerValue, a[5].integerValue, a[6].integerValue);
        if (a[8].integerValue == 1) {
            NSInteger mh = (isTime && a.count >= 18) ? a[16].integerValue : 0;
            NSInteger mm = (isTime && a.count >= 18) ? a[17].integerValue : 0;
            p.minDate = MakeDate(a[9].integerValue, a[10].integerValue, a[11].integerValue, mh, mm);
        }
        if (a[12].integerValue == 1) p.maxDate = MakeDate(a[13].integerValue, a[14].integerValue, a[15].integerValue, 23, 59);
        [p sizeToFit];

        NSAlert* alert = [NSAlert new];
        alert.messageText = isTime ? @"Select time" : @"Select date";
        [alert addButtonWithTitle:@"OK"];
        [alert addButtonWithTitle:@"Cancel"];
        alert.accessoryView = p;

        void (^finish)(NSModalResponse) = ^(NSModalResponse r) {
            if (r == NSAlertFirstButtonReturn) {
                NSDateComponents* c = [Cal() components:(NSCalendarUnitYear | NSCalendarUnitMonth | NSCalendarUnitDay | NSCalendarUnitHour | NSCalendarUnitMinute)
                                               fromDate:p.dateValue];
                Send([NSString stringWithFormat:@"%@|ok|%ld|%ld|%ld|%ld|%ld", reqId,
                      (long)c.year, (long)c.month, (long)c.day, (long)c.hour, (long)c.minute]);
            } else {
                Send([NSString stringWithFormat:@"%@|cancel", reqId]);
            }
        };

        [NSApp activateIgnoringOtherApps:YES];
        NSWindow* w = NSApp.keyWindow ?: NSApp.mainWindow;
        if (w) [alert beginSheetModalForWindow:w completionHandler:finish];
        else finish([alert runModal]);
    });
}

}
