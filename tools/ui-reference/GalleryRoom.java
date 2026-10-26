import java.applet.AppletContext;
import java.applet.AppletStub;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.io.PrintWriter;
import java.lang.reflect.Field;
import java.net.URL;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.Enumeration;
import java.util.Hashtable;
import javax.imageio.ImageIO;
import y.controls.*;
import y.po.PoolTableCreator;
import y.po.PoolTableOptions;
import y.po.YahooPool;
import y.utils.*;
import y.ycontrols.TableList;
import y.yutils.Table;

/**
 * Room scenes (the table list, the Game Options dialog, the invite / boot frame) built with the real Java classes
 * around a y.po.YahooPool that is not started as an applet (strings from the us dictionary, table settings set
 * directly), screenshotted under Xvfb with fonts.conf. GalleryRoomTests builds the same scenes in C#.
 *
 * Usage: java GalleryRoom <out dir> <scene>...
 *   The scene "room_properties" writes room_properties.txt instead: the Hashtable order Java's Game Options dialog
 *   gives for several choices (as makeTable sends them).
 */
public class GalleryRoom {
    static final String DICT = Gallery.legacyDictionary();
    static final Color RATING_RED = new Color(200, 48, 48);
    static final Color RATING_PURPLE = new Color(152, 100, 200);

    /** The applet, with makeTable recorded instead of sent. */
    static class GalleryApplet extends YahooPool {
        Hashtable<String, String> made;

        @Override
        public void makeTable(Hashtable<String, String> properties) {
            made = properties;
        }
    }

    static class Stub implements AppletStub {
        public boolean isActive() { return false; }
        public URL getDocumentBase() { return null; }
        public URL getCodeBase() { return null; }
        public String getParameter(String name) { return null; }
        public AppletContext getAppletContext() { return null; }
        public void appletResize(int width, int height) { }
    }

    static GalleryApplet applet;

    public static void main(String[] args) throws Exception {
        applet = new GalleryApplet();
        applet.setStub(new Stub());
        applet.stringLookuper.read(Files.readAllBytes(Paths.get(DICT)));
        applet.tableSettings = new PoolTableOptions(applet);
        applet.tables = new Table[256];
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            if (scene.equals("room_properties")) {
                properties(new File(args[0], "room_properties.txt"));
                continue;
            }
            Frame frame = new Frame(scene);
            frame.setUndecorated(true);
            Processor processor = new Processor(frame);
            applet.processor = processor;
            YahooContainer c = processor.defaultContainer;
            Object built = build(scene, c, processor);
            Component canvas;
            if (built instanceof IdFrame) {
                IdFrame f = (IdFrame) built;
                f.setLocation(0, 0);
                f.setVisible(true);
                Thread.sleep(700);
                act(scene, f.container, built);
                Thread.sleep(500);
                canvas = f.container.canvas;
            } else {
                frame.pack();
                frame.setLocation(0, 0);
                frame.setVisible(true);
                Thread.sleep(700);
                act(scene, c, built);
                Thread.sleep(500);
                canvas = c.canvas;
            }
            Point p = canvas.getLocationOnScreen();
            BufferedImage img = robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight()));
            ImageIO.write(img, "png", new File(args[0], scene + ".png"));
            System.out.println(scene + " " + canvas.getWidth() + "x" + canvas.getHeight());
            if (built instanceof IdFrame)
                ((IdFrame) built).setVisible(false);
            frame.dispose();
            processor.timerHandler.terminate();
        }
        System.exit(0);
    }

    static Object field(Object o, String name) throws Exception {
        Class<?> k = o.getClass();
        while (k != null) {
            try {
                Field f = k.getDeclaredField(name);
                f.setAccessible(true);
                return f.get(o);
            } catch (NoSuchFieldException e) {
                k = k.getSuperclass();
            }
        }
        throw new NoSuchFieldException(name);
    }

    static Hashtable<String, String> props(String... kv) {
        Hashtable<String, String> h = new Hashtable<String, String>();
        for (int i = 0; i < kv.length; i += 2)
            h.put(kv[i], kv[i + 1]);
        return h;
    }

    static Id id(String name) {
        return new Id(name, name);
    }

    static Table newTable(TableList list, int number, Hashtable<String, String> properties) {
        Table t = new Table(applet, number, properties, -1);
        applet.tables[number] = t;
        list.add(t);
        return t;
    }

    /** What the room does when a player joins a table, then sits (seat -1: watches). */
    static void join(TableList list, Table t, Id id, int seat) {
        id.tables.addElement(t);
        t.ids.addElement(id);
        list.remove(t);
        if (seat != -1)
            list.notifySit(t, seat, id);
    }

    static Id kate, fats;
    static Table t1, t3, t5, t7, t9, t12, t14;

    static void fillTables(TableList list) {
        t1 = newTable(list, 1, props("eightBallGame", ""));
        t3 = newTable(list, 3, props("rd", "", "eightBallGame", ""));
        t5 = newTable(list, 5, props("rd", "", "eightBallGame", "", "timer", "30"));
        t7 = newTable(list, 7, props("training", ""));
        t9 = newTable(list, 9, props("rd", "", "nineBallGame", "", "timer", "20", "dc", "Good players only please"));
        t12 = newTable(list, 12, props("eightBallGame", ""));
        t14 = newTable(list, 14, props("nineBallGame", ""));
        join(list, t3, id("pool_shark77"), 0);
        fats = id("minnesota_fats");
        join(list, t5, fats, 0);
        join(list, t5, id("Sharpshooter"), 1);
        kate = id("cue_ball_kate");
        join(list, t5, kate, -1);
        join(list, t5, id("jdoe1999"), -1);
        join(list, t5, id("bankshot"), -1);
        join(list, t7, id("lucky_break"), 0);
        join(list, t9, id("kitchen_rail"), 1);
        join(list, t9, id("rackem_up"), -1);
        join(list, t12, id("zz_top_spin"), 0);
        join(list, t12, id("eightball_eddie_the_great"), 1);
        list.qx(t12, 1);
        join(list, t14, id("cornerpocket"), 0);
        list.qx(t14, 2);
        list.rx(fats, RATING_RED);
    }

    static Object build(String scene, YahooContainer c, Processor processor) {
        if (scene.startsWith("room_tables")) {
            YahooControl box = new YahooControl(500, 280);
            c.addChildObject(box, 0, 0, 4);
            TableList list = new TableList(applet, applet.lookupString(0x66500b80), applet.lookupString(0x665000e2));
            box.addChildObject(list, 1, 1, 0, 0, true);
            fillTables(list);
            return list;
        }
        if (scene.startsWith("room_options")) {
            c.addChildObject(new YahooComponent(380, 320), 0, 0, 0);
            PoolTableCreator creator = new PoolTableCreator();
            creator.container = c;
            creator.applet = applet;
            creator.createDialog();
            return creator;
        }
        if (scene.startsWith("room_idframe")) {
            YahooListBox list = new YahooListBox();
            IdFrame f = new IdFrame(applet, processor, applet, list, applet.lookupString(0x66500179), false);
            String[] names = { "pool_shark77", "minnesota_fats", "cue_ball_kate", "jdoe1999", "bankshot" };
            for (String n : names)
                list.add(n, id(n));
            return f;
        }
        return null;
    }

    static long when = 100000;

    static void send(YahooContainer c, int id, int x, int y) {
        when += 1000;
        c.mb(new Event(c, when, id, x, y, 0, 0));
    }

    static void click(YahooContainer c, int x, int y) {
        send(c, Event.MOUSE_DOWN, x, y);
        send(c, Event.MOUSE_UP, x, y);
    }

    static void click(YahooContainer c, YahooComponent comp) {
        click(c, comp.getWorldLeft(c) + 5, comp.getWorldTop(c) + 5);
    }

    /** The y of a table's first seat row on screen. */
    static int tableY(TableList list, YahooContainer c, Table t) throws Exception {
        YahooComponent canvas = (YahooComponent) field(list, "c123");
        return canvas.getWorldTop(c) + t.d - (Integer) field(list, "d123");
    }

    static void act(String scene, YahooContainer c, Object built) throws Exception {
        if (built instanceof TableList) {
            TableList list = (TableList) built;
            YahooComponent canvas = (YahooComponent) field(list, "c123");
            int cx = canvas.getWorldLeft(c);
            if (scene.equals("room_tables_join_pressed")) {
                // Mouse down on table 3's free seat.
                send(c, Event.MOUSE_DOWN, cx + 72 + 78 + 20, tableY(list, c, t3) + 5);
            } else if (scene.equals("room_tables_name_pressed")) {
                // Mouse down on minnesota_fats, at table 5.
                send(c, Event.MOUSE_DOWN, cx + 72 + 20, tableY(list, c, t5) + 5);
            } else if (scene.equals("room_tables_watch_pressed")) {
                send(c, Event.MOUSE_DOWN, cx + 40, tableY(list, c, t9) + 5);
            } else if (scene.equals("room_tables_changed")) {
                // Sharpshooter stands up (table 5 is open again), table 1's options change, table 12 becomes
                // public, table 7 closes, a click on Watch.
                Id sharp = t5.sit[1];
                list.notifySit(t5, 1, null);
                t5.ids.removeElement(sharp);
                list.remove(t5);
                list.notifyChangeProperties(t1, props("rd", "", "nineBallGame", "", "dc", "Beginners welcome"));
                list.qx(t12, 0);
                list.notifyClose(t7);
                list.rx(kate, RATING_PURPLE);
                click(c, cx + 40, tableY(list, c, t1) + 5);
            }
        } else if (built instanceof PoolTableCreator) {
            Object dialog = field(built, "a");
            if (scene.equals("room_options_9ball_timer")) {
                click(c, (YahooComponent) field(dialog, "chkNineBallGame"));
                click(c, (YahooComponent) field(dialog, "chkTimer"));
            } else if (scene.equals("room_options_training")) {
                click(c, (YahooComponent) field(dialog, "chkNineBallTraining"));
            }
        } else if (built instanceof IdFrame) {
            IdFrame f = (IdFrame) built;
            if (scene.equals("room_idframe_selected")) {
                YahooListBox list = f.if_c;
                YahooComponent canvas = (YahooComponent) field(field(list, "ylb_D"), "c123");
                int itemHeight = (Integer) field(list, "itemHeight");
                click(c, canvas.getWorldLeft(c) + 5, canvas.getWorldTop(c) + itemHeight * 2 + 2);
            }
        }
        c.vb();
    }

    /** One combination of choices in the Game Options dialog: clicks, timer text, description. */
    static final Object[][] COMBOS = {
        { "default", new String[0], null, null },
        { "nineball_timer", new String[] { "chkNineBallGame", "chkTimer" }, null, null },
        { "eightball_timer45", new String[] { "chkTimer" }, "45", null },
        { "eightball_training", new String[] { "chkTraining" }, null, null },
        { "nineball_training", new String[] { "chkNineBallTraining" }, null, null },
        { "eightball_unrated_noff_desc", new String[] { "chkRated", "chkForceForfeit" }, null, "  friendly game  " },
        { "nineball_all", new String[] { "chkNineBallGame", "chkTimer", "chkForceForfeit" }, "15", "Good players only" },
        { "training_then_eightball", new String[] { "chkTraining", "chkEightBallGame", "chkTimer" }, "7", null },
        { "timer_text_empty", new String[] { "chkTimer" }, "", null },
    };

    static void properties(File out) throws Exception {
        PrintWriter w = new PrintWriter(out, "UTF-8");
        for (Object[] combo : COMBOS) {
            Frame frame = new Frame("props");
            Processor processor = new Processor(frame);
            applet.processor = processor;
            YahooContainer c = processor.defaultContainer;
            c.addChildObject(new YahooComponent(380, 320), 0, 0, 0);
            PoolTableCreator creator = new PoolTableCreator();
            creator.container = c;
            creator.applet = applet;
            creator.createDialog();
            frame.pack();
            frame.setVisible(true);
            Thread.sleep(300);
            Object dialog = field(creator, "a");
            for (String box : (String[]) combo[1])
                click(c, (YahooComponent) field(dialog, box));
            if (combo[2] != null)
                ((YahooTextBox) field(dialog, "txtTimer")).setText((String) combo[2]);
            if (combo[3] != null)
                ((YahooTextBox) field(field(dialog, "ptc_o"), "td_a")).setText((String) combo[3]);
            applet.made = null;
            click(c, (YahooComponent) field(dialog, "l"));
            StringBuilder sb = new StringBuilder((String) combo[0]);
            for (Enumeration<String> e = applet.made.keys(); e.hasMoreElements();) {
                String k = e.nextElement();
                sb.append('\t').append(k).append('=').append(applet.made.get(k));
            }
            w.println(sb);
            System.out.println(sb);
            frame.dispose();
            processor.timerHandler.terminate();
        }
        w.close();
    }
}
