import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import javax.imageio.ImageIO;
import y.controls.*;
import y.utils.*;
import y.dialogs.*;

/**
 * Builds toolkit scenes with the real Java classes and screenshots them (run under Xvfb with fonts.conf). The
 * C# tests build the same scenes (GalleryTests) and compare.
 *
 * Usage: java Gallery <out dir> <scene>...
 */
public class Gallery {
    /**
     * The applet's English dictionary, from the legacy Java repo (ygames): -Dypool.ldict=<file>, else
     * $YPOOL_LEGACY_REPO/newyahoo/yog/y/po/us-ti.ldict, else ../ygames/... relative to the working directory (the
     * repo root, with ygames next to it).
     */
    static String legacyDictionary() {
        String file = System.getProperty("ypool.ldict");
        if (file != null)
            return file;
        String repo = System.getenv("YPOOL_LEGACY_REPO");
        return new File(repo != null ? repo : "../ygames", "newyahoo/yog/y/po/us-ti.ldict").getPath();
    }

    public static void main(String[] args) throws Exception {
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            Frame frame = new Frame(scene);
            frame.setUndecorated(true);
            Processor processor = new Processor(frame);
            YahooContainer c = processor.defaultContainer;
            build(scene, c);
            frame.pack();
            frame.setLocation(0, 0);
            frame.setVisible(true);
            Thread.sleep(700);
            act(scene, c);
            Thread.sleep(500);
            Component canvas = c.canvas;
            Point p = canvas.getLocationOnScreen();
            BufferedImage img = robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight()));
            ImageIO.write(img, "png", new File(args[0], scene + ".png"));
            System.out.println(scene + " " + canvas.getWidth() + "x" + canvas.getHeight());
            frame.dispose();
            processor.timerHandler.terminate();
        }
        System.exit(0);
    }

    static void build(String scene, YahooContainer c) {
        switch (scene) {
            case "labels": {
                c.addChildObject(new YahooLabel("Left aligned"), 1, 1, 0, 0);
                c.addChildObject(new YahooLabel("Centred", YahooLabel.yl_a, 120), 1, 1, 0, 1);
                c.addChildObject(new YahooLabel("Right", YahooLabel.yl_c, 120), 1, 1, 0, 2);
                c.addChildObject(new YahooLabel("Two\nlines"), 1, 1, 0, 3);
                YahooLabel big = new YahooLabel("Bold 14");
                big.Oo(0, 1, 14);
                c.addChildObject(big, 1, 1, 0, 4);
                YahooLabel blue = new YahooLabel("Blue on yellow");
                blue.setForeColor(Color.blue);
                blue.setBackColor(new Color(0xffffcc));
                c.addChildObject(blue, 1, 1, 0, 5);
                break;
            }
            case "buttons": {
                c.addChildObject(new YahooButton("Play Now"), 0, 0, 2);
                c.addChildObject(new YahooButton("Create Table"), 0, 1, 2);
                YahooButton off = new YahooButton("Start Game");
                off.setEnabled(false);
                c.addChildObject(off, 0, 2, 2);
                YahooButton colored = new YahooButton("Exit Games");
                colored.nc(Color.black, new Color(0x999966), new Color(0xcccc99), Color.black, Color.white, Color.darkGray);
                c.addChildObject(colored, 0, 3, 2);
                c.addChildObject(new YahooButton("Pressed"), 0, 4, 2);
                break;
            }
            case "dialog_ok":
            case "dialog_yesno": {
                c.setBackColor(new Color(0x999966));
                c.addChildObject(new YahooComponent(300, 200), 1, 1, 0, 0);
                break;
            }
            case "panels": {
                c.setBackColor(new Color(0x88aeb2));
                c.addChildObject(new YahooPannel("Table Type", new YahooButton("Public"), new Color(0x336699), Color.white), 0, 0, 4);
                c.addChildObject(new YahooPannel("Options", new YahooLabel("8-ball."), new Color(0x336699), Color.white), 0, 1, 4);
                break;
            }
        }
    }

    static final StringLookuper STRINGS = new StringLookuper() {
        public String lookupString(int id) {
            switch (id) {
                case 0x66500164: return "Message";
                case 0x66500165: return "OK";
                case 0x66500041: return "Yes";
                case 0x66500042: return "No";
                default: return "X";
            }
        }
    };

    /** Input after showing (pressing a button: the toolkit's own event path). */
    static void act(String scene, YahooContainer c) {
        if (scene.equals("dialog_ok"))
            new OkDialog(c, "You have been booted from table 3.", STRINGS);
        if (scene.equals("dialog_yesno"))
            new YesNoDialog(STRINGS, c, "A game is running at table 5.\nDo you want to watch?", null);
        if (scene.startsWith("dialog_"))
            c.vb(); // dialogs are overlays: they appear with the next repaint (in the applet, the click that opened them)
        if (scene.equals("buttons")) {
            YahooComponent b = (YahooComponent) c.components.elementAt(4);
            int x = b.getWorldLeft(c) + 5, y = b.getWorldTop(c) + 5;
            c.mb(new Event(c, System.currentTimeMillis(), Event.MOUSE_DOWN, x, y, 0, 0));
            c.vb();
        }
    }
}
