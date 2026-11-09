// Copyright (c) Meta Platforms, Inc. and affiliates.
package com.meta.psocache;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.pm.PackageManager;
import android.database.Cursor;
import android.net.Uri;
import android.util.Log;
import java.io.IOException;
import java.io.InputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.nio.file.StandardCopyOption;

// Extends ContentProvider in order to get the onCreate callback on library initialization.
// See: https://www.andretietz.com/2017/09/06/autoinitialise-android-library/

/**
 * Initializes the Vulkan PSO cache by copying an existing cache from the application.
 */
public class VulkanCacheInitializer extends ContentProvider {

    @Override
    public boolean onCreate() {
        Log.d("Unity", "Beginning Vulkan PSO cache initialization...");
        Log.d("Unity", "Device Info: " + android.os.Build.MODEL + " " + android.os.Build.DEVICE + " " + android.os.Build.PRODUCT);

        String cacheSuffix = "quest3";

        // Quest 2 (hollywood) and Quest Pro (seacliff) have the same GPU (Adreno 650) and use the Quest 2 cache;
        // Quest 3 and Quest 3S (Adreno 740) use the Quest 3 cache
        if (android.os.Build.DEVICE.equals("hollywood") || android.os.Build.DEVICE.equals("seacliff"))
        {
            cacheSuffix = "quest2";
        }

        Log.d("Unity", "Using " + cacheSuffix + " variant...");

        // Unity 6 reads and saves its Vulkan PSO cache in the app's internal cache folder (Unity 2022.3 used the external one)
        Path androidFilePath = Paths.get(getContext().getCacheDir().getAbsolutePath(), "vulkan_pso_cache.bin");

        try (InputStream file = getContext().getAssets().open("vulkan_pso_cache_" + cacheSuffix + ".bin")) {
            // Keep the cache Unity saved on this headset, unless the app was updated since (it may be from an older build or Unity version)
            if (Files.exists(androidFilePath) && Files.getLastModifiedTime(androidFilePath).toMillis() > getAppUpdateTime()) {
                Log.d("Unity", "Vulkan PSO cache already exists at " + androidFilePath);
            } else {
                Log.d("Unity", "Copying Vulkan PSO cache to " + androidFilePath);
                Files.copy(file, androidFilePath, StandardCopyOption.REPLACE_EXISTING);
            }
        } catch (IOException e) {
            Log.e("Unity", "Failed to initialize Vulkan PSO cache: " + e.toString());
        }
        return true;
    }

    private long getAppUpdateTime() {
        try {
            return getContext().getPackageManager().getPackageInfo(getContext().getPackageName(), 0).lastUpdateTime;
        } catch (PackageManager.NameNotFoundException e) {
            return 0;
        }
    }

    @Override
    public Cursor query(Uri uri, String[] strings, String s, String[] strings1, String s1) {
        return null;
    }

    @Override
    public String getType(Uri uri) {
        return "";
    }

    @Override
    public Uri insert(Uri uri, ContentValues contentValues) {
        return null;
    }

    @Override
    public int delete(Uri uri, String s, String[] strings) {
        return 0;
    }

    @Override
    public int update(Uri uri, ContentValues contentValues, String s, String[] strings) {
        return 0;
    }
}
