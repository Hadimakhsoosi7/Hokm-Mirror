package com.avringames.hokm.voice;

import android.content.Context;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;
import io.livekit.android.ConnectOptions;
import io.livekit.android.LiveKit;
import io.livekit.android.LiveKitOverrides;
import io.livekit.android.RoomOptions;
import io.livekit.android.room.Room;
import io.livekit.android.room.participant.LocalParticipant;
import io.livekit.android.room.participant.ParticipantPermission;
import io.livekit.android.room.track.LocalTrackPublication;
import io.livekit.android.room.track.Track;
import java.util.concurrent.CancellationException;
import kotlin.ResultKt;
import kotlin.Unit;
import kotlin.coroutines.Continuation;
import kotlin.coroutines.CoroutineContext;
import kotlin.coroutines.intrinsics.IntrinsicsKt;
import kotlinx.coroutines.Dispatchers;
import kotlinx.coroutines.Job;
import kotlinx.coroutines.JobKt;

public final class VoiceRoomMicrophone {
    public interface Callback {
        void onComplete(boolean published, String error);
    }

    public interface ConnectionCallback {
        void onConnected();
        void onDisconnected();
        void onFailed(String reason);
    }

    private static final Handler MAIN = new Handler(Looper.getMainLooper());
    private static final long TIMEOUT_MS = 6500;
    private static final String TAG = "HokmManagedVoice";
    private static volatile Session activeSession;
    private static PublishRequest pending;

    private VoiceRoomMicrophone() {}

    public static Room getRoom() {
        Session session = activeSession;
        return session != null ? session.room : null;
    }

    public static void connect(Context context, String url, String token, ConnectionCallback callback) {
        MAIN.post(() -> {
            closeSession();
            try {
                Room room = LiveKit.INSTANCE.create(context.getApplicationContext(), new RoomOptions(),
                    new LiveKitOverrides());
                Session session = new Session(room, callback);
                activeSession = session;
                session.connect(url, token);
            } catch (RuntimeException error) {
                closeSession();
                callback.onFailed(error.getClass().getSimpleName());
            }
        });
    }

    public static void disconnect() {
        MAIN.post(() -> {
            Session session = activeSession;
            if (session == null) return;
            closeSession();
            session.callback.onDisconnected();
        });
    }

    private static void closeSession() {
        Session session = activeSession;
        if (session == null) return;
        if (pending != null) pending.stop(false, "disconnected");
        activeSession = null;
        MAIN.removeCallbacks(session.watch);
        session.job.cancel(new CancellationException("Managed voice room closed"));
        try {
            session.room.disconnect();
        } catch (RuntimeException error) {
            Log.w(TAG, "Disconnect: " + error.getClass().getSimpleName());
        }
        try {
            session.room.release();
        } catch (RuntimeException error) {
            Log.w(TAG, "Release: " + error.getClass().getSimpleName());
        }
    }

    private static final class Session implements Continuation<Unit> {
        final Room room;
        final ConnectionCallback callback;
        final Job job = JobKt.Job((Job) null);
        final Runnable watch = this::checkConnection;

        Session(Room room, ConnectionCallback callback) {
            this.room = room;
            this.callback = callback;
        }

        void connect(String url, String token) {
            try {
                // Default ConnectOptions subscribe to audio without publishing a microphone or camera.
                // The legacy Unity bridge publishes a microphone immediately after joining.
                Object result = room.connect(url, token, new ConnectOptions(), this);
                if (result != IntrinsicsKt.getCOROUTINE_SUSPENDED()) finish(result);
            } catch (Exception error) {
                closeSession();
                callback.onFailed(error.getClass().getSimpleName());
            }
        }

        @Override public CoroutineContext getContext() {
            return Dispatchers.getMain().plus(job);
        }

        @Override public void resumeWith(Object result) {
            MAIN.post(() -> finish(result));
        }

        private void finish(Object result) {
            if (activeSession != this) return;
            try {
                ResultKt.throwOnFailure(result);
                room.setMicrophoneMute(true);
            } catch (Throwable error) {
                closeSession();
                callback.onFailed(error.getClass().getSimpleName());
                return;
            }
            callback.onConnected();
            MAIN.postDelayed(watch, 400);
        }

        private void checkConnection() {
            if (activeSession != this) return;
            if (room.getState() == Room.State.DISCONNECTED) {
                closeSession();
                callback.onDisconnected();
            } else {
                MAIN.postDelayed(watch, 400);
            }
        }
    }

    public static void setEnabled(boolean enabled, Callback callback) {
        MAIN.post(() -> {
            if (pending != null) pending.stop(false, "cancelled");
            Room room = getRoom();
            if (room == null) {
                callback.onComplete(false, "disconnected");
                return;
            }

            if (!enabled) {
                // Local mute must also take effect while LiveKit is reconnecting.
                try {
                    room.setMicrophoneMute(true);
                } catch (RuntimeException error) {
                    callback.onComplete(false, error.getClass().getSimpleName());
                    return;
                }
                callback.onComplete(true, "");
                return;
            }

            if (room.getState() != Room.State.CONNECTED) {
                callback.onComplete(false, "disconnected");
                return;
            }

            pending = new PublishRequest(room, callback);
            pending.start();
        });
    }

    private static final class PublishRequest {
        private final Room room;
        private final Callback callback;
        private final Job job = JobKt.Job((Job) null);
        private final long deadline = SystemClock.elapsedRealtime() + TIMEOUT_MS;
        private boolean publishing;
        private final Runnable timeout = () -> stop(false, publishing ? "publish_timeout" : "permission_timeout");
        private final Runnable waitForPermission = this::tryPublish;

        PublishRequest(Room room, Callback callback) {
            this.room = room;
            this.callback = callback;
        }

        void start() {
            MAIN.postDelayed(timeout, TIMEOUT_MS);
            tryPublish();
        }

        private void tryPublish() {
            if (pending != this) return;
            if (!isCurrentRoom()) {
                stop(false, "disconnected");
                return;
            }
            if (SystemClock.elapsedRealtime() >= deadline) {
                stop(false, "permission_timeout");
                return;
            }

            LocalParticipant participant = room.getLocalParticipant();
            ParticipantPermission permissions = participant.getPermissions();
            if (permissions == null || !permissions.getCanPublish()) {
                MAIN.postDelayed(waitForPermission, 100);
                return;
            }

            try {
                publishing = true;
                Object result = participant.setMicrophoneEnabled(true, new Continuation<Unit>() {
                    @Override public CoroutineContext getContext() {
                        return Dispatchers.getMain().plus(job);
                    }

                    @Override public void resumeWith(Object result) {
                        MAIN.post(() -> finish(participant, result));
                    }
                });
                if (result != IntrinsicsKt.getCOROUTINE_SUSPENDED()) finish(participant, result);
            } catch (RuntimeException error) {
                stop(false, error.getClass().getSimpleName());
            }
        }

        private void finish(LocalParticipant participant, Object result) {
            if (pending != this) return;
            try {
                ResultKt.throwOnFailure(result);
                LocalTrackPublication mic = participant.getTrackPublication(Track.Source.MICROPHONE);
                boolean published = isCurrentRoom() && mic != null && mic.getTrack() != null && !mic.getMuted();
                stop(published, published ? "" : "track_missing");
            } catch (Throwable error) {
                stop(false, error.getClass().getSimpleName());
            }
        }

        private boolean isCurrentRoom() {
            return room == getRoom() && room.getState() == Room.State.CONNECTED;
        }

        private void stop(boolean published, String error) {
            if (pending != this) return;
            pending = null;
            MAIN.removeCallbacks(timeout);
            MAIN.removeCallbacks(waitForPermission);
            if (!published) job.cancel(new CancellationException("Microphone publication stopped"));
            if (room == getRoom()) {
                try {
                    room.setMicrophoneMute(!published);
                } catch (RuntimeException failure) {
                    callback.onComplete(false, failure.getClass().getSimpleName());
                    return;
                }
            }
            callback.onComplete(published, error);
        }
    }
}
