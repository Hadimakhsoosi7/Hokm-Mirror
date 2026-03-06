#import "TetraUtil_IOS.h"
#import <Foundation/Foundation.h>
#import <CommonCrypto/CommonDigest.h>

extern "C" {
    const char* IOSGetDeviceModelUniqueName();
}

const char* IOSGetDeviceModelUniqueName() {
    NSBundle *mainBundle = [NSBundle mainBundle];
    NSString *filePath = [mainBundle pathForResource:@"UnityFramework" ofType:@"" inDirectory:@"Frameworks/UnityFramework.framework"];

    NSFileManager *fileManager = [NSFileManager defaultManager];
    BOOL fileExists = [fileManager fileExistsAtPath:filePath];

    if (fileExists) {
        NSError *error;
        NSData *fileData = [NSData dataWithContentsOfFile:filePath options:NSDataReadingUncached error:&error];
        NSLog(@"file data %tu",fileData.length);
        if (fileData) {
            unsigned char digest[CC_MD5_DIGEST_LENGTH];
            CC_MD5_CTX md5Context;
            CC_MD5_Init(&md5Context);
            CC_MD5_Update(&md5Context, [fileData bytes], (CC_LONG)[fileData length]);
            CC_MD5_Final(digest, &md5Context);

            NSMutableString *md5Hash = [NSMutableString stringWithCapacity:CC_MD5_DIGEST_LENGTH * 2];
            for (int i = 0; i < CC_MD5_DIGEST_LENGTH; i++) {
                [md5Hash appendFormat:@"%02x", digest[i]];
            }
            
            const char *result = [md5Hash UTF8String];
            return result;
        } else {
            // An error occurred while reading the file
            return NULL;
        }
    }
    return NULL;
}
