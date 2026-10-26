import java.awt.*;
import java.awt.event.InputEvent;
import java.awt.event.KeyEvent;
import java.io.*;
import javax.imageio.ImageIO;

/** Scripted mouse/keyboard/screenshots for any X display (same commands as AppletHost, no applet). */
public class RobotDriver {
    public static void main(String[] args) throws Exception {
        Robot robot = new Robot();
        robot.setAutoDelay(10);
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in));
        String line;
        while ((line = in.readLine()) != null) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] p = line.split(" ", 2);
            String rest = p.length > 1 ? p[1] : "";
            String[] a = rest.split(" ");
            switch (p[0]) {
                case "wait": Thread.sleep(Integer.parseInt(a[0])); break;
                case "move": robot.mouseMove(i(a[0]), i(a[1])); break;
                case "click": robot.mouseMove(i(a[0]), i(a[1])); robot.mousePress(InputEvent.BUTTON1_DOWN_MASK); robot.mouseRelease(InputEvent.BUTTON1_DOWN_MASK); break;
                case "down": robot.mouseMove(i(a[0]), i(a[1])); robot.mousePress(InputEvent.BUTTON1_DOWN_MASK); break;
                case "up": robot.mouseMove(i(a[0]), i(a[1])); robot.mouseRelease(InputEvent.BUTTON1_DOWN_MASK); break;
                case "type":
                    for (char ch : rest.toCharArray()) {
                        boolean shift = Character.isUpperCase(ch) || "!@#$%^&*()_+{}|:\"<>?~".indexOf(ch) >= 0;
                        int code = KeyEvent.getExtendedKeyCodeForChar(ch);
                        if (shift) robot.keyPress(KeyEvent.VK_SHIFT);
                        robot.keyPress(code); robot.keyRelease(code);
                        if (shift) robot.keyRelease(KeyEvent.VK_SHIFT);
                    }
                    break;
                case "key": { int code = KeyEvent.class.getField("VK_" + rest).getInt(null); robot.keyPress(code); robot.keyRelease(code); break; }
                case "shot": ImageIO.write(robot.createScreenCapture(new Rectangle(i(a[1]), i(a[2]), i(a[3]), i(a[4]))), "png", new File(a[0])); break;
                case "quit": System.exit(0);
            }
            System.out.println("ok " + line);
        }
        System.exit(0);
    }
    static int i(String s) { return Integer.parseInt(s); }
}
