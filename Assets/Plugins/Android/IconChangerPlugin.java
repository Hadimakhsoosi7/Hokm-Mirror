package Com.awringames.Hokmbaz; // حتماً پکیج‌نیم خودت را اینجا بنویس

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;
import android.util.Log;

public class IconChangerPlugin extends BroadcastReceiver {

    // این متد زمانی اجرا می‌شود که آلارم ۳ ساعته به صدا دربیاید
    @Override
    public void onReceive(Context context, Intent intent) {
        String packageName = context.getPackageName();
        PackageManager pm = context.getPackageManager();

        ComponentName defaultIcon = new ComponentName(packageName, packageName + ".DefaultIcon");
        ComponentName sadIcon = new ComponentName(packageName, packageName + ".SadIcon");

        // آیکون غمگین فعال و آیکون اصلی غیرفعال می‌شود
        pm.setComponentEnabledSetting(sadIcon, PackageManager.COMPONENT_ENABLED_STATE_ENABLED, PackageManager.DONT_KILL_APP);
        pm.setComponentEnabledSetting(defaultIcon, PackageManager.COMPONENT_ENABLED_STATE_DISABLED, PackageManager.DONT_KILL_APP);
        
        Log.d("IconChanger", "Icon changed to Sad completely offline!");
    }

    // متد کمکی برای تنظیم کردن آلارم از داخل یونیتی
    public static void scheduleSadIcon(Context context, int delayInSeconds) {
        AlarmManager alarmManager = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        Intent intent = new Intent(context, IconChangerPlugin.class);
        
        int flags = PendingIntent.FLAG_UPDATE_CURRENT;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            flags |= PendingIntent.FLAG_IMMUTABLE;
        }
        
        PendingIntent pendingIntent = PendingIntent.getBroadcast(context, 0, intent, flags);
        long triggerTime = System.currentTimeMillis() + (delayInSeconds * 1000L);
        
        // تنظیم دقیق آلارم برای اندرویدهای جدید
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            if (alarmManager.canScheduleExactAlarms()) {
                alarmManager.setExact(AlarmManager.RTC_WAKEUP, triggerTime, pendingIntent);
            } else {
                alarmManager.set(AlarmManager.RTC_WAKEUP, triggerTime, pendingIntent);
            }
        } else {
            alarmManager.setExact(AlarmManager.RTC_WAKEUP, triggerTime, pendingIntent);
        }
    }

    // متد کمکی برای لغو آلارم وقتی کاربر به بازی برمی‌گردد
    public static void cancelSadIcon(Context context) {
        AlarmManager alarmManager = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        Intent intent = new Intent(context, IconChangerPlugin.class);
        
        int flags = PendingIntent.FLAG_UPDATE_CURRENT;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            flags |= PendingIntent.FLAG_IMMUTABLE;
        }
        
        PendingIntent pendingIntent = PendingIntent.getBroadcast(context, 0, intent, flags);
        alarmManager.cancel(pendingIntent);
    }
}