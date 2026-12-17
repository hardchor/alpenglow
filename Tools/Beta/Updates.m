#import <Cocoa/Cocoa.h>
#import <Sparkle/Sparkle.h>

// Unity calls on its main thread. macOS owns the application menu and
// Sparkle presents all dialogs on the AppKit thread.
int AlpenglowUpdate(int manual) {
    dispatch_async(dispatch_get_main_queue(), ^{
        static SPUStandardUpdaterController *controller;
        if (!controller) {
            controller = [[SPUStandardUpdaterController alloc]
                initWithStartingUpdater:YES updaterDelegate:nil userDriverDelegate:nil];
            NSMenu *menu = NSApp.mainMenu.itemArray.firstObject.submenu;
            if (menu.numberOfItems > 0) {
                NSMenuItem *item = [menu insertItemWithTitle:@"Check for Updates…"
                    action:@selector(checkForUpdates:) keyEquivalent:@"" atIndex:1];
                item.target = controller;
            }
        }
        if (manual) [controller checkForUpdates:nil];
    });
    return 1;
}
