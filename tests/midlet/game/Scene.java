import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Graphics;

public class Scene extends Canvas {
    int x = 20;
    protected void paint(Graphics g) {
        g.setColor(0xFFFFFF);
        g.fillRect(0, 0, getWidth(), getHeight());
        g.setColor(0x00ABA9);
        g.fillRect(x, 40, 30, 30);
        g.setColor(0x000000);
        g.drawString("x=" + x, 10, 10, Graphics.LEFT | Graphics.TOP);
    }
    protected void keyPressed(int keyCode) {
        int action = getGameAction(keyCode);
        if (action == Canvas.RIGHT) x += 10;
        if (action == Canvas.LEFT) x -= 10;
        repaint();
    }
}
