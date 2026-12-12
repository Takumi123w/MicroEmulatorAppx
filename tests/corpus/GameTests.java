// A small game-style simulation: tile map, sprites in a Vector, a state machine and seeded random.
import java.util.Random;
import java.util.Vector;

public class GameTests {
    static final int W = 12, H = 8;

    static class Sprite {
        int x, y, dx, dy;
        int state;
        Sprite(int x, int y, int dx, int dy) { this.x = x; this.y = y; this.dx = dx; this.dy = dy; }
        boolean alive() { return state != 2; }
    }

    static int[][] buildMap(Random r) {
        int[][] map = new int[H][W];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                map[y][x] = (y == 0 || y == H - 1 || x == 0 || x == W - 1) ? 1 : ((r.nextInt() & 7) == 0 ? 1 : 0);
        return map;
    }

    static boolean blocked(int[][] map, int x, int y) {
        if (x < 0 || y < 0 || x >= W || y >= H) return true;
        return map[y][x] != 0;
    }

    public static String run() {
        Random r = new Random(2024L);
        int[][] map = buildMap(r);
        Vector sprites = new Vector();
        for (int i = 0; i < 6; i++) {
            int x, y;
            do {
                x = (r.nextInt() & 0x7fffffff) % W;
                y = (r.nextInt() & 0x7fffffff) % H;
            } while (blocked(map, x, y));
            int dx = ((r.nextInt() & 1) == 0) ? 1 : -1;
            int dy = ((r.nextInt() & 1) == 0) ? 1 : -1;
            sprites.addElement(new Sprite(x, y, dx, dy));
        }

        int bounces = 0;
        int kills = 0;
        long checksum = 0;
        StringBuffer trace = new StringBuffer();
        for (int tick = 0; tick < 60; tick++) {
            for (int i = 0; i < sprites.size(); i++) {
                Sprite s = (Sprite) sprites.elementAt(i);
                if (!s.alive()) continue;
                if (blocked(map, s.x + s.dx, s.y)) { s.dx = -s.dx; bounces++; }
                if (blocked(map, s.x, s.y + s.dy)) { s.dy = -s.dy; bounces++; }
                if (!blocked(map, s.x + s.dx, s.y)) s.x += s.dx;
                if (!blocked(map, s.x, s.y + s.dy)) s.y += s.dy;
                checksum = checksum * 31 + s.x * 7 + s.y;
                // Sprites that touch the same cell as an earlier sprite get "killed".
                for (int j = 0; j < i; j++) {
                    Sprite o = (Sprite) sprites.elementAt(j);
                    if (o.alive() && o.x == s.x && o.y == s.y) {
                        s.state = 2;
                        kills++;
                        break;
                    }
                }
            }
            if (tick % 20 == 19) trace.append('t').append(tick).append(':').append(kills).append(' ');
        }
        StringBuffer grid = new StringBuffer();
        for (int y = 0; y < H; y++) {
            for (int x = 0; x < W; x++) {
                char c = map[y][x] != 0 ? '#' : '.';
                for (int i = 0; i < sprites.size(); i++) {
                    Sprite s = (Sprite) sprites.elementAt(i);
                    if (s.alive() && s.x == x && s.y == y) c = (char) ('A' + i);
                }
                grid.append(c);
            }
            grid.append('\n');
        }
        return "bounces " + bounces + " kills " + kills + " checksum " + checksum + "\n"
            + trace + "\n" + grid;
    }
}
