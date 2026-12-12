// A representative J2ME game, compiled from plain Java against the MIDP stubs and loaded from a
// jar at runtime, exactly like a third-party game. It uses the API surface real MIDlets rely on:
// Font metrics, text drawing, all the primitive shapes, mutable images, drawRegion transforms,
// clipping/translation, key game actions and the CLDC maths/random/time helpers.
import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Font;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
import javax.microedition.lcdui.game.Sprite;
import java.util.Random;

public class StarFighter extends MIDlet {
    static Board board;
    static Display display;

    public static class Board extends Canvas {
        int shipX = 40;
        int score = 0;
        Font hudFont = Font.getFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_SMALL);
        Image ship;
        Graphics shipG;

        Board() {
            ship = Image.createImage(8, 8);
            shipG = ship.getGraphics();
            shipG.setColor(0x00FF00);
            shipG.fillRect(0, 2, 8, 4);
        }

        protected void paint(Graphics g) {
            g.setColor(0x000000);
            g.fillRect(0, 0, getWidth(), getHeight());

            g.setFont(hudFont);
            g.setColor(0xFFFFFF);
            g.drawString("SCORE", 2, 2, Graphics.LEFT | Graphics.TOP);
            g.drawChars(new char[] { '1', '2', '3', '4' }, 0, 4, 60, 2, Graphics.LEFT | Graphics.TOP);
            g.drawSubstring("ABCDEFG", 2, 3, 100, 2, Graphics.LEFT | Graphics.TOP);

            g.drawImage(ship, shipX, 50, Graphics.LEFT | Graphics.TOP);
            g.drawRegion(ship, 0, 0, 4, 8, Sprite.TRANS_MIRROR, shipX + 20, 50, Graphics.LEFT | Graphics.TOP);

            g.setColor(0x0000FF);
            g.drawRoundRect(2, 20, 60, 12, 6, 6);
            g.drawArc(70, 20, 12, 12, 0, 180);
            g.setColor(0xFF0000);
            g.fillRoundRect(2, 36, 20, 8, 4, 4);
            g.fillArc(70, 36, 12, 12, 0, 180);
            g.setColor(0x00FFFF);
            g.fillTriangle(2, 54, 10, 54, 6, 60);

            g.setStrokeStyle(Graphics.DOTTED);
            g.drawLine(0, 62, getWidth(), 62);
            g.setStrokeStyle(Graphics.SOLID);

            g.setClip(0, 70, 30, 10);
            g.setColor(0xFFFF00);
            g.fillRect(0, 70, 30, 10);
            g.setClip(0, 0, getWidth(), getHeight());

            g.translate(150, 70);
            g.setColor(0xFF00FF);
            g.fillRect(0, 0, 5, 5);
            g.translate(-150, -70);
        }

        protected void keyPressed(int keyCode) {
            int action = getGameAction(keyCode);
            if (action == LEFT) shipX -= 5;
            else if (action == RIGHT) shipX += 5;
            else if (action == FIRE) score += 10;
            repaint();
        }

        int shipX() { return shipX; }
        int score() { return score; }
    }

    protected void startApp() throws MIDletStateChangeException {
        board = new Board();
        display = Display.getDisplay(this);
        display.setCurrent(board);
    }

    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}

    public static int fireCount() { return board.score(); }

    // Values a real game computes through the CLDC/MIDP APIs, for the host test to compare.
    public static String probe() {
        Font f = Font.getFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_SMALL);
        Font def = Font.getDefaultFont();
        Font spec = Font.getFont(Font.FONT_STATIC_TEXT);
        StringBuffer sb = new StringBuffer();
        sb.append(f.getHeight()).append(',');
        sb.append(f.getBaselinePosition()).append(',');
        sb.append(f.stringWidth("Hi")).append(',');
        sb.append(f.charWidth('A')).append(',');
        sb.append(f.substringWidth("Hello", 1, 3)).append(',');
        sb.append(f.getFace()).append(',').append(f.getStyle()).append(',').append(f.getSize()).append(',');
        sb.append(f.isBold() ? 1 : 0).append(',').append(f.isPlain() ? 1 : 0).append(',');
        sb.append(def.getFace()).append(',').append(spec.getFace()).append(',');
        Random r = new Random(42);
        sb.append(Math.abs(-7)).append(',').append(r.nextInt(100) >= 0 ? 1 : 0).append(',');
        sb.append(System.currentTimeMillis() > 0 ? 1 : 0).append(',');
        sb.append(display.isColor() ? 1 : 0).append(',').append(display.numColors()).append(',');
        sb.append(display.getCurrent() == board ? 1 : 0).append(',');
        sb.append(board.getKeyName(board.getKeyCode(Canvas.FIRE))).append(',');
        sb.append(board.getGameAction(board.getKeyCode(Canvas.LEFT))).append(',');
        sb.append(board.hasPointerEvents() ? 1 : 0).append(',');
        sb.append(board.isDoubleBuffered() ? 1 : 0);
        return sb.toString();
    }
}
