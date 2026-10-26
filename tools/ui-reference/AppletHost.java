import java.applet.Applet;
import java.applet.AppletContext;
import java.applet.AppletStub;
import java.applet.AudioClip;
import java.awt.*;
import java.awt.event.InputEvent;
import java.awt.event.KeyEvent;
import java.awt.image.BufferedImage;
import java.io.*;
import java.net.URL;
import java.util.*;
import javax.imageio.ImageIO;

/**
 * Runs the Java pool applet in an undecorated frame at (0,0) and takes scripted input from stdin, so
 * reference screenshots of the original UI can be taken under Xvfb (no window manager: every Frame sits
 * exactly where the applet put it, without decorations).
 *
 * Usage: java -cp <client classes>:. AppletHost <codebase dir> key=value ... < script
 *
 * Script commands (one per line, '#' comments):
 *   wait <ms>                      sleep
 *   move <x> <y>                   mouse to screen (x, y)
 *   click <x> <y>                  left click
 *   down <x> <y> / up <x> <y>      press / release
 *   drag <x1> <y1> <x2> <y2>       press, move in steps, release
 *   type <text>                    type characters
 *   key <name>                     ENTER, TAB, BACK_SPACE, ESCAPE, ...
 *   shot <file.png> [x y w h]      screenshot (default: the applet)
 *   window <file.png> <title-part> screenshot of the first window whose title contains the text
 *   windows                        print every visible window: title and bounds
 *   quit
 */
public class AppletHost implements AppletStub, AppletContext {
    private final Map<String, String> params = new HashMap<>();
    private final URL codeBase;
    private final Applet applet;
    private final Frame frame;
    private final Robot robot;

    public static void main(String[] args) throws Exception {
        new AppletHost(args).run();
    }

    AppletHost(String[] args) throws Exception {
        codeBase = new File(args[0]).toURI().toURL();
        for (int i = 1; i < args.length; i++) {
            int eq = args[i].indexOf('=');
            params.put(args[i].substring(0, eq).toLowerCase(Locale.ROOT), args[i].substring(eq + 1));
        }
        String code = params.getOrDefault("code", "y.po.YahooPool");
        int width = Integer.parseInt(params.getOrDefault("width", "1024"));
        int height = Integer.parseInt(params.getOrDefault("height", "768"));
        robot = new Robot();
        robot.setAutoDelay(10);
        frame = new Frame("applet");
        frame.setUndecorated(true);
        frame.setLayout(new BorderLayout());
        applet = (Applet) Class.forName(code).getDeclaredConstructor().newInstance();
        applet.setStub(this);
        applet.setPreferredSize(new Dimension(width, height));
        frame.add(applet, BorderLayout.CENTER);
        frame.setBounds(0, 0, width, height);
        frame.setVisible(true);
        applet.init();
        applet.start();
        frame.validate();
        System.out.println("ready");
    }

    void run() throws Exception {
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in));
        String line;
        while ((line = in.readLine()) != null) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#"))
                continue;
            String[] p = line.split(" ", 2);
            String rest = p.length > 1 ? p[1] : "";
            int[] n = ints(rest);
            switch (p[0]) {
                case "wait": Thread.sleep(n[0]); break;
                case "move": robot.mouseMove(n[0], n[1]); break;
                case "click":
                    robot.mouseMove(n[0], n[1]);
                    robot.mousePress(InputEvent.BUTTON1_DOWN_MASK);
                    robot.mouseRelease(InputEvent.BUTTON1_DOWN_MASK);
                    break;
                case "down": robot.mouseMove(n[0], n[1]); robot.mousePress(InputEvent.BUTTON1_DOWN_MASK); break;
                case "up": robot.mouseMove(n[0], n[1]); robot.mouseRelease(InputEvent.BUTTON1_DOWN_MASK); break;
                case "drag":
                    robot.mouseMove(n[0], n[1]);
                    robot.mousePress(InputEvent.BUTTON1_DOWN_MASK);
                    for (int s = 1; s <= 10; s++)
                        robot.mouseMove(n[0] + (n[2] - n[0]) * s / 10, n[1] + (n[3] - n[1]) * s / 10);
                    robot.mouseRelease(InputEvent.BUTTON1_DOWN_MASK);
                    break;
                case "type": type(rest); break;
                case "key": key(KeyEvent.class.getField("VK_" + rest).getInt(null), false); break;
                case "shot": {
                    String[] a = rest.split(" ");
                    Rectangle r = a.length >= 5
                        ? new Rectangle(Integer.parseInt(a[1]), Integer.parseInt(a[2]), Integer.parseInt(a[3]), Integer.parseInt(a[4]))
                        : new Rectangle(applet.getLocationOnScreen(), applet.getSize());
                    save(robot.createScreenCapture(r), a[0]);
                    break;
                }
                case "window": {
                    String[] a = rest.split(" ", 2);
                    Window w = find(a[1]);
                    if (w == null)
                        System.out.println("no window " + a[1]);
                    else
                        save(robot.createScreenCapture(new Rectangle(w.getLocationOnScreen(), w.getSize())), a[0]);
                    break;
                }
                case "windows":
                    for (Window w : Window.getWindows())
                        if (w.isShowing())
                            System.out.println("window \"" + title(w) + "\" " + w.getLocationOnScreen().x + " " + w.getLocationOnScreen().y + " " + w.getWidth() + " " + w.getHeight());
                    break;
                case "quit": System.exit(0);
                default: System.out.println("unknown command " + p[0]);
            }
            System.out.println("ok " + line);
        }
        System.exit(0);
    }

    private static String title(Window w) {
        return w instanceof Frame ? ((Frame) w).getTitle() : w instanceof Dialog ? ((Dialog) w).getTitle() : w.getName();
    }

    private static Window find(String part) {
        for (Window w : Window.getWindows())
            if (w.isShowing() && title(w) != null && title(w).contains(part))
                return w;
        return null;
    }

    private static void save(BufferedImage image, String file) throws IOException {
        ImageIO.write(image, "png", new File(file));
    }

    private void type(String text) {
        for (char ch : text.toCharArray()) {
            int code = KeyEvent.getExtendedKeyCodeForChar(ch);
            key(code, Character.isUpperCase(ch) || "!@#$%^&*()_+{}|:\"<>?~".indexOf(ch) >= 0);
        }
    }

    private void key(int code, boolean shift) {
        if (shift)
            robot.keyPress(KeyEvent.VK_SHIFT);
        robot.keyPress(code);
        robot.keyRelease(code);
        if (shift)
            robot.keyRelease(KeyEvent.VK_SHIFT);
    }

    private static int[] ints(String s) {
        String[] a = s.trim().split("\\s+");
        int[] r = new int[a.length];
        for (int i = 0; i < a.length; i++)
            try { r[i] = Integer.parseInt(a[i]); } catch (NumberFormatException e) { r[i] = 0; }
        return r;
    }

    // ---- AppletStub / AppletContext ----
    public boolean isActive() { return true; }
    public URL getDocumentBase() { return codeBase; }
    public URL getCodeBase() { return codeBase; }
    public String getParameter(String name) { return params.get(name.toLowerCase(Locale.ROOT)); }
    public AppletContext getAppletContext() { return this; }
    public void appletResize(int width, int height) { }
    public AudioClip getAudioClip(URL url) { return null; }
    public Image getImage(URL url) { return Toolkit.getDefaultToolkit().getImage(url); }
    public Applet getApplet(String name) { return null; }
    public Enumeration<Applet> getApplets() { return Collections.enumeration(Collections.singletonList(applet)); }
    public void showDocument(URL url) { System.out.println("showDocument " + url); }
    public void showDocument(URL url, String target) { System.out.println("showDocument " + url + " " + target); }
    public void showStatus(String status) { }
    public void setStream(String key, InputStream stream) { }
    public InputStream getStream(String key) { return null; }
    public Iterator<String> getStreamKeys() { return Collections.emptyIterator(); }
}
