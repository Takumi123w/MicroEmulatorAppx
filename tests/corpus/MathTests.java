// java.lang.Math and integer/long helpers used for physics and scoring.
public class MathTests {
    static int scale(double v) { return (int) Math.round(v * 1000.0); }

    public static String run() {
        StringBuffer out = new StringBuffer();
        out.append(Math.abs(-5)).append(' ').append(Math.abs(-2.5)).append(' ')
           .append(Math.min(3, -4)).append(' ').append(Math.max(3L, 9L)).append(' ')
           .append(Math.min(1.5f, 0.5f)).append(' ').append(Math.max(-1.0, -2.0)).append('\n');
        out.append(Math.sqrt(144.0)).append(' ').append(Math.pow(2, 10)).append(' ')
           .append(Math.floor(-2.5)).append(' ').append(Math.ceil(2.1)).append(' ')
           .append(Math.round(2.5)).append(' ').append(Math.round(-2.5)).append(' ')
           .append(Math.round(2.4f)).append('\n');
        out.append(scale(Math.sin(1.0))).append(' ').append(scale(Math.cos(0.0))).append(' ')
           .append(scale(Math.atan2(1.0, 1.0))).append(' ').append(scale(Math.exp(1.0))).append(' ')
           .append(scale(Math.log(10.0))).append(' ').append(scale(Math.toRadians(180.0))).append(' ')
           .append(scale(Math.toDegrees(Math.PI / 2))).append('\n');
        double r = Math.random();
        out.append("random ").append(r >= 0.0 && r < 1.0).append('\n');
        // Integer division and rounding used for pixel grids.
        int tile = 16;
        int x = -33;
        out.append(x / tile).append(' ').append(x % tile).append(' ')
           .append(Math.abs(x) % tile).append(' ').append((x + 1000 * tile) / tile - 1000).append('\n');
        long score = 0;
        for (int i = 1; i <= 200; i++) score += (long) i * i * i;
        out.append("score ").append(score).append(' ').append(score * score).append('\n');
        out.append("int ").append(Integer.MAX_VALUE + Integer.MAX_VALUE).append(' ')
           .append(Long.MIN_VALUE / -1L).append(' ').append(Math.abs(Integer.MIN_VALUE)).append('\n');
        return out.toString();
    }
}
