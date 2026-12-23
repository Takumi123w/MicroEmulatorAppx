import java.util.Timer;
import java.util.TimerTask;

// Validation paths of Runtime/src Timer / TimerTask, checked against the JDK's messages.
public class RtTimer {
    public static String run() {
        StringBuffer sb = new StringBuffer();
        Timer t = new Timer();
        TimerTask a = new TimerTask() { public void run() { } };
        try { t.schedule(a, -1L); sb.append('X'); } catch (IllegalArgumentException e) { sb.append(e.getMessage()); }
        try { t.schedule(a, 1L, -1L); sb.append('X'); } catch (IllegalArgumentException e) { sb.append('|').append(e.getMessage()); }
        sb.append(';');
        t.schedule(a, 60000L);
        try { t.schedule(a, 60000L); sb.append('X'); } catch (IllegalStateException e) { sb.append(e.getMessage()); }
        sb.append(';');
        sb.append(a.cancel()).append(a.cancel()).append(';');
        TimerTask fresh = new TimerTask() { public void run() { } };
        sb.append(fresh.cancel()).append(';');
        t.cancel();
        try { t.schedule(new TimerTask() { public void run() { } }, 1000L); sb.append('X'); }
        catch (IllegalStateException e) { sb.append(e.getMessage()); }
        return sb.toString();
    }
}
