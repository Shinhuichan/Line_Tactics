package com.linetactics;

import android.app.PictureInPictureParams;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.util.Rational;
import com.unity3d.player.UnityPlayerGameActivity;

// 작은 창(PiP): 경기 중에 홈으로 나가면 게임이 작은 창으로 뜨고 계속 돈다. 작은 창은 보기만 한다.
public class PipActivity extends UnityPlayerGameActivity {
    public static volatile boolean wanted; // 경기 중일 때 Game/Pip.cs가 켠다
    public static volatile boolean inPip;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private boolean kept; // 멈춘 상태의 게임을 다시 돌려 놓았다

    @Override
    protected void onUserLeaveHint() {
        super.onUserLeaveHint();
        if (!wanted || Build.VERSION.SDK_INT < 26 || !getPackageManager().hasSystemFeature(PackageManager.FEATURE_PICTURE_IN_PICTURE)) return;
        try {
            enterPictureInPictureMode(new PictureInPictureParams.Builder().setAspectRatio(new Rational(16, 9)).build());
        } catch (IllegalStateException | IllegalArgumentException e) {
            android.util.Log.w("LineTactics", "PiP: " + e.getMessage());
        }
    }

    @Override
    protected void onPause() {
        super.onPause();
        handler.post(this::keepRunning);
    }

    @Override
    public void onPictureInPictureModeChanged(boolean on, Configuration config) {
        super.onPictureInPictureModeChanged(on, config);
        inPip = on;
        if (on) handler.post(this::keepRunning);
    }

    // 작은 창은 화면에 보이지만 안드로이드는 '일시정지'로 알리므로, Unity를 다시 돌린다.
    private void keepRunning() {
        if (kept || Build.VERSION.SDK_INT < 26 || !isInPictureInPictureMode()) return;
        kept = true;
        super.onResume();
    }

    @Override
    protected void onResume() {
        kept = false;
        super.onResume();
    }

    // 작은 창을 닫으면 다시 멈춘다.
    @Override
    protected void onStop() {
        if (kept) {
            kept = false;
            super.onPause();
        }
        super.onStop();
    }
}
