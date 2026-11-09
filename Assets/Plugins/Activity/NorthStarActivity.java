// Copyright (c) Meta Platforms, Inc. and affiliates.

package com.meta.northstar;
import com.unity3d.player.UnityPlayerGameActivity;
import android.os.Bundle;
import android.util.Log;
import android.content.IntentFilter;
import androidx.core.content.ContextCompat;

public class NorthStarActivity extends UnityPlayerGameActivity 
{
	ProfileCommandReceiver profileCommandReceiver;

	protected void onCreate(Bundle savedInstanceState) 
	{
		super.onCreate(savedInstanceState);

		profileCommandReceiver = new ProfileCommandReceiver();
		// Exported so that adb (the shell user) can send profiling commands; Android 14 requires the flag
		ContextCompat.registerReceiver(this, profileCommandReceiver, new IntentFilter("com.meta.northstar"), ContextCompat.RECEIVER_EXPORTED);
	}

	@Override
	protected void onDestroy() 
	{
		if (profileCommandReceiver != null) 
		{
			unregisterReceiver(profileCommandReceiver);
			profileCommandReceiver = null;
		}
		super.onDestroy();
	}
}