import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.*;
import java.nio.file.*;
import javax.imageio.ImageIO;

/** Renders a drawing-ops script with AWT's non-antialiased loops (as the applet's canvas did) to a PNG. */
public class Primitives {
    public static void main(String[] args) throws IOException {
        BufferedImage img = null;
        Graphics g = null;
        java.util.ArrayDeque<Graphics> stack = new java.util.ArrayDeque<>();
        for (String line : Files.readAllLines(Paths.get(args[0]))) {
            String[] a = line.split(" ");
            switch (a[0]) {
                case "size":
                    img = new BufferedImage(i(a[1]), i(a[2]), BufferedImage.TYPE_INT_RGB);
                    g = img.getGraphics();
                    break;
                // push x y w h: g.create(x, y, w, h) (translation + clip, as each component's graphics); pop: back.
                case "push": { Color c = g.getColor(); stack.push(g); g = g.create(i(a[1]), i(a[2]), i(a[3]), i(a[4])); g.setColor(c); break; }
                case "pop": { Color c = g.getColor(); g.dispose(); g = stack.pop(); g.setColor(c); break; }
                case "color": g.setColor(new Color(i(a[1]), i(a[2]), i(a[3]))); break;
                case "fill": g.fillRect(i(a[1]), i(a[2]), i(a[3]), i(a[4])); break;
                case "rect": g.drawRect(i(a[1]), i(a[2]), i(a[3]), i(a[4])); break;
                case "line": g.drawLine(i(a[1]), i(a[2]), i(a[3]), i(a[4])); break;
                case "oval": g.drawOval(i(a[1]), i(a[2]), i(a[3]), i(a[4])); break;
                case "foval": g.fillOval(i(a[1]), i(a[2]), i(a[3]), i(a[4])); break;
                case "3d": g.fill3DRect(i(a[1]), i(a[2]), i(a[3]), i(a[4]), a[5].equals("1")); break;
                case "rrect": g.fillRoundRect(i(a[1]), i(a[2]), i(a[3]), i(a[4]), i(a[5]), i(a[6])); break;
                case "poly": case "fpoly": {
                    int n = i(a[1]);
                    Polygon p = new Polygon();
                    for (int k = 0; k < n; k++) p.addPoint(i(a[2 + 2 * k]), i(a[3 + 2 * k]));
                    if (a[0].equals("poly")) g.drawPolygon(p); else g.fillPolygon(p);
                    break;
                }
                case "font": g.setFont(new Font(a[1], i(a[2]), i(a[3]))); break;
                case "text": g.drawString(line.split(" ", 4)[3], i(a[1]), i(a[2])); break;
            }
        }
        ImageIO.write(img, "png", new File(args[1]));
    }

    static int i(String s) { return Integer.parseInt(s); }
}
