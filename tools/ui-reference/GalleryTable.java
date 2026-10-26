import java.applet.AppletContext;
import java.applet.AppletStub;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.net.URL;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.Hashtable;
import javax.imageio.ImageIO;
import y.controls.*;
import y.po.PoolTableOptions;
import y.po.YahooPool;
import y.po.YahooPoolTable;
import y.utils.*;
import y.ycontrols.*;
import y.ydialogs.*;
import y.yutils.*;

/**
 * Table window scenes: the real y.po.YahooPoolTable built with setup() around a y.po.YahooPool that is not started
 * as an applet (strings from the us dictionary), shown in its own YahooTableFrame (TableTitle opens it), driven
 * through the table's own methods and screenshotted under Xvfb with fonts.conf. GalleryTableTests builds the same
 * scenes in C# with the ported controls and a fake table, and compares everything but the pool drawing area.
 *
 * Usage: java GalleryTable <out dir> <scene>...
 *   For each scene it also writes <scene>.txt: the rectangles excluded from the comparison (the PoolArea, and in
 *   small windows the English control it lends to the buttons column), as "x y w h" in canvas coordinates, and
 *   the preferred size and background of each.
 */
public class GalleryTable {
    static final String DICT = Gallery.legacyDictionary();

    static class Stub implements AppletStub {
        public boolean isActive() { return false; }
        public URL getDocumentBase() { return null; }
        public URL getCodeBase() { return null; }
        public String getParameter(String name) { return null; }
        public AppletContext getAppletContext() { return null; }
        public void appletResize(int width, int height) { }
    }

    static YahooPool applet;

    public static void main(String[] args) throws Exception {
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            Frame frame = new Frame(scene);
            Processor processor = new Processor(frame);
            if (scene.equals("table_bubble")) {
                bubbles(robot, frame, processor, new File(args[0], scene + ".png"));
                continue;
            }
            newApplet(processor, scene);
            YahooPoolTable table = build(scene);
            YahooFrame tf = (YahooFrame) field(sitParser(table, TableTitle.class), "frame");
            tf.setLocation(0, 0);
            Thread.sleep(800);
            act(scene, table);
            tf.container.vb();
            Thread.sleep(600);
            Component canvas = tf.container.canvas;
            Point p = canvas.getLocationOnScreen();
            BufferedImage img = robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight()));
            ImageIO.write(img, "png", new File(args[0], scene + ".png"));
            writeInfo(new File(args[0], scene + ".txt"), table, tf.container);
            System.out.println(scene + " " + canvas.getWidth() + "x" + canvas.getHeight());
            tf.setVisible(false);
            tf.dispose();
            frame.dispose();
            processor.timerHandler.terminate();
        }
        System.exit(0);
    }

    /** The status bubble (y.ycontrols._cls88), plain (as the table uses it) and framed, over coloured areas. */
    static void bubbles(Robot robot, Frame frame, Processor processor, File out) throws Exception {
        frame.setUndecorated(true);
        YahooContainer c = processor.defaultContainer;
        String[] texts = { "Click a 'Sit' button to join the game.", "Two lines:\nwaiting for opponent" };
        for (int k = 0; k < 4; k++) {
            YahooControl area = new YahooControl(260, 90);
            area.setBackColor(k % 2 == 0 ? new Color(0x2d6d2b) : new Color(0x669999));
            c.addChildObject(area, 1, 1, k % 2, k / 2);
            _cls88 bubble = new _cls88(k >= 2);
            if (k < 2) {
                bubble.setBackColor(Color.white);
                bubble.setForeColor(Color.black);
            }
            bubble.Ro(texts[k % 2]);
            area.addChildObject(bubble, 0, 0, true);
        }
        frame.pack();
        frame.setLocation(0, 0);
        frame.setVisible(true);
        Thread.sleep(700);
        c.vb();
        Thread.sleep(500);
        Component canvas = c.canvas;
        Point p = canvas.getLocationOnScreen();
        ImageIO.write(robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight())), "png", out);
        System.out.println(out.getName() + " " + canvas.getWidth() + "x" + canvas.getHeight());
        frame.dispose();
        processor.timerHandler.terminate();
    }

    static void newApplet(Processor processor, String scene) throws Exception {
        applet = new YahooPool();
        applet.setStub(new Stub());
        applet.stringLookuper.read(Files.readAllBytes(Paths.get(DICT)));
        applet.processor = processor;
        applet.tableSettings = new PoolTableOptions(applet);
        applet.tables = new Table[256];
        applet.myId = "me";
        setField(applet, "ratingmilestones", Boolean.TRUE);
        applet.avatars = new AvatarImageList();
        // Deterministic avatars (the C# side uses the same pictures).
        Image[] images = ((YahooImageList) applet.avatars).image;
        for (int k = 0; k < images.length; k++)
            images[k] = avatar(k);
        if (scene.contains("small"))
            ((Hashtable<String, String>) field(applet, "idPropertyes")).put("games_common_smallwindows", "1");
        addId("me");
        addId("minnesota_fats");
        addId("Sharpshooter");
        addId("cue_ball_kate");
    }

    static Id addId(String name) {
        Id id = new Id(name, name);
        applet.ids.put(name, id);
        return id;
    }

    /** A 23x34 picture coloured by n (stands in for avatar n). */
    static Image avatar(int n) {
        int w = 23, h = 34;
        int[] p = new int[w * h];
        int face = 0xff000000 | ((n * 53 + 80) & 255) << 16 | ((n * 97 + 40) & 255) << 8 | ((n * 31 + 150) & 255);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) {
                int v;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                    v = 0;
                else if ((x + y) % 7 == 0)
                    v = 0xff000000;
                else
                    v = face;
                p[y * w + x] = v;
            }
        BufferedImage img = new BufferedImage(w, h, BufferedImage.TYPE_INT_ARGB);
        img.setRGB(0, 0, w, h, p, 0, w);
        return img;
    }

    static Object field(Object o, String name) throws Exception {
        Field f = findField(o.getClass(), name);
        return f.get(o);
    }

    static void setField(Object o, String name, Object value) throws Exception {
        findField(o.getClass(), name).set(o, value);
    }

    static Field findField(Class<?> k, String name) throws Exception {
        while (k != null) {
            try {
                Field f = k.getDeclaredField(name);
                f.setAccessible(true);
                return f;
            } catch (NoSuchFieldException e) {
                k = k.getSuperclass();
            }
        }
        throw new NoSuchFieldException(name);
    }

    static Object call(Object o, String name, Class<?>[] types, Object... args) throws Exception {
        Class<?> k = o.getClass();
        while (k != null) {
            try {
                Method m = k.getDeclaredMethod(name, types);
                m.setAccessible(true);
                return m.invoke(o, args);
            } catch (NoSuchMethodException e) {
                k = k.getSuperclass();
            }
        }
        throw new NoSuchMethodException(name);
    }

    static Object sitParser(YahooTable table, Class<?> type) {
        for (Object o : table.sitParsers)
            if (type.isInstance(o))
                return o;
        return null;
    }

    static Hashtable<String, String> props(String... kv) {
        Hashtable<String, String> h = new Hashtable<String, String>();
        for (int i = 0; i < kv.length; i += 2)
            h.put(kv[i], kv[i + 1]);
        return h;
    }

    static YahooPoolTable build(String scene) throws Exception {
        Hashtable<String, String> p = scene.contains("training") ? props("training", "")
                : props("eightBallGame", "", "rd", "");
        Table t = new Table(applet, 1, p, -1);
        applet.tables[1] = t;
        YahooPoolTable table = new YahooPoolTable();
        t.yahooTable = table;
        call(table, "setup", new Class<?>[] { Table.class, AbstractYahooGamesApplet.class,
                y.net.YahooConnectionThread.class }, t, applet, null);
        // The overlay's message is random: use the first one.
        for (YahooComponent c : ((YahooFrame) field(sitParser(table, TableTitle.class), "frame")).container.components)
            if (c instanceof PoolTopMessageOverlay)
                setField(c, "message", ((String[]) field(c, "MESSAGES"))[scene.contains("longmsg") ? 49 : 0]);
        return table;
    }

    static void sit(YahooPoolTable table, int seat, String name, int avatar) {
        table.doSit(seat, avatar, applet.ids.get(name));
    }

    /** Chat lines and players, the same in every scene. */
    static void chat(YahooPoolTable table) {
        table.logMessage("*** minnesota_fats joined the table.", Color.blue);
        table.logMessage("minnesota_fats: anyone for a quick game of 8-ball?");
        table.logMessage("*** Sharpshooter joined the table.", Color.blue);
        TableControlContainer tcc = table.tableControlContainer;
        for (String name : new String[] { "minnesota_fats", "Sharpshooter", "me" })
            tcc.idList.add(name, applet.ids.get(name));
    }

    static void act(String scene, YahooPoolTable table) throws Exception {
        chat(table);
        String base = scene.replace("_longmsg", "");
        switch (base) {
        case "table_watch":
        case "table_training":
        case "table_small":
            break;
        case "table_one":
            sit(table, 0, "minnesota_fats", 3);
            break;
        case "table_both":
            sit(table, 0, "minnesota_fats", 3);
            sit(table, 1, "Sharpshooter", 5);
            break;
        case "table_ready":
        case "table_notready":
            sit(table, 0, "me", 2);
            sit(table, 1, "Sharpshooter", 5);
            if (base.equals("table_ready")) {
                ((boolean[]) field(table, "sitBegin"))[1] = true;
                call(table, "Kq", new Class<?>[0]);
            }
            break;
        case "table_host":
            call(table, "doChangeHost", new Class<?>[] { String.class }, "me");
            sit(table, 1, "cue_ball_kate", 1);
            break;
        case "table_training_sat":
            sit(table, 0, "me", 4);
            break;
        case "table_gameover":
            new GameOverDialog(table.tableControlContainer, applet, new YahooLabel("minnesota_fats won the game!"),
                    null, null);
            break;
        case "table_gameover_logo":
            new GameOverDialog(table.tableControlContainer, applet, new YahooLabel("Sharpshooter won the game!"),
                    logo(), "http://example.com/");
            break;
        case "table_abort":
            sit(table, 0, "me", 2);
            new AbortGameDialog(table);
            break;
        case "table_forfeit":
            sit(table, 0, "me", 2);
            sit(table, 1, "Sharpshooter", 5);
            new ForceForfeitDialog(table, applet.lookupString(0x66500098), 1);
            break;
        case "table_cancelreq":
        case "table_savereq": {
            sit(table, 0, "me", 2);
            sit(table, 1, "Sharpshooter", 5);
            SaveCancel sc = (SaveCancel) sitParser(table, SaveCancel.class);
            byte[] body = { 1, (byte) (base.equals("table_savereq") ? 1 : 0) };
            sc.handleParseData((byte) '=', new java.io.DataInputStream(new java.io.ByteArrayInputStream(body)));
            break;
        }
        case "table_resign": {
            sit(table, 0, "me", 2);
            sit(table, 1, "Sharpshooter", 5);
            // The Resign button is disabled until a game starts; send its action event as a click would.
            YahooButton b = table.btnResign;
            b.doEvent(new Event(b, Event.ACTION_EVENT, null));
            break;
        }
        }
    }

    /** An 88x31 sponsor logo. */
    static Image logo() {
        int w = 88, h = 31;
        BufferedImage img = new BufferedImage(w, h, BufferedImage.TYPE_INT_ARGB);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                img.setRGB(x, y, x == 0 || y == 0 || x == w - 1 || y == h - 1 ? 0xff000080
                        : ((x / 8 + y / 8) % 2 == 0 ? 0xffffcc00 : 0xff3366cc));
        return img;
    }

    static void writeInfo(File file, YahooPoolTable table, YahooContainer c) throws Exception {
        StringBuilder sb = new StringBuilder();
        YahooComponent area = (YahooComponent) field(table, "poolArea");
        info(sb, "poolArea", area, c);
        YahooComponent english = (YahooComponent) field(area, "english");
        if (!isInside(english, area))
            info(sb, "english", english, c);
        for (int k = 0; k < table.sits.length; k++)
            if (table.sits[k] != null)
                info(sb, "seat" + k, table.sits[k], c);
        for (YahooComponent d : table.tableControlContainer.components)
            if (d instanceof y.dialogs.YahooCustomDialog)
                info(sb, "dialog", d, c);
        Files.write(file.toPath(), sb.toString().getBytes("UTF-8"));
    }

    static boolean isInside(YahooComponent comp, YahooComponent ancestor) {
        for (YahooComponent p = comp; p != null; p = p.getParent())
            if (p == ancestor)
                return true;
        return false;
    }

    static void info(StringBuilder sb, String name, YahooComponent comp, YahooContainer c) {
        Color bg = comp instanceof SitContainer ? comp.getParent().getBackColor() : comp.getBackColor();
        sb.append(name).append(' ').append(comp.getWorldLeft(c)).append(' ').append(comp.getWorldTop(c)).append(' ')
                .append(comp.getWidth()).append(' ').append(comp.getHeight()).append(" pref ")
                .append(comp.getWidth1()).append(' ').append(comp.getHeight1()).append(" bg ")
                .append(bg == null ? "null" : Integer.toHexString(bg.getRGB() & 0xffffff)).append('\n');
    }
}
