import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.io.PrintWriter;
import java.lang.reflect.Field;
import java.nio.file.Files;
import java.util.Hashtable;
import java.util.Vector;
import javax.imageio.ImageIO;
import y.controls.*;
import y.utils.*;
import y.po.*;
import y.ycontrols.SitContainer;
import common.io.YData;
import common.po.*;

/**
 * Scenes of the pool table drawing (y.po: PoolArea, PoolAimer, CueSprite, Aim, English, PowerBar, BallSprite, the
 * editors and the select-type dialog) with the real Java classes, screenshotted like Gallery.java. The C# side is
 * tests/YPool.Client.Tests/GalleryPoolTests.cs: the same game state (a common.po.Pool set up and started with the
 * same calls), the same input, compared pixel for pixel.
 *
 * Usage: java GalleryPool <out dir> <scene>...   ("images" writes the pixels of every generated image to <out dir>/pool_images.txt.gz)
 */
public class GalleryPool {
    static y.po.YahooPool applet;

    public static void main(String[] args) throws Exception {
        applet = new y.po.YahooPool();
        applet.stringLookuper.read(Files.readAllBytes(new File(Gallery.legacyDictionary()).toPath()));
        Thread.setDefaultUncaughtExceptionHandler((t, e) -> { e.printStackTrace(); System.exit(1); });
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            if (scene.equals("images")) {
                dumpImages(new File(args[0], "pool_images.txt.gz"));
                continue;
            }
            Frame frame = new Frame(scene);
            frame.setUndecorated(true);
            Processor processor = new Processor(frame);
            YahooContainer c = processor.defaultContainer;
            Scene s = build(scene, c);
            frame.pack();
            frame.setLocation(0, 0);
            frame.setVisible(true);
            Thread.sleep(700);
            act(scene, c, s);
            c.invalidate();
            c.vb();
            Thread.sleep(600);
            Component canvas = c.canvas;
            java.awt.Point p = canvas.getLocationOnScreen();
            BufferedImage img = robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight()));
            ImageIO.write(img, "png", new File(args[0], scene + ".png"));
            System.out.println(scene + " " + canvas.getWidth() + "x" + canvas.getHeight() + (s != null && s.handler != null ? " " + s.handler.log : ""));
            frame.dispose();
            processor.timerHandler.terminate();
        }
        System.exit(0);
    }

    /** Every image of YahooPoolImageList, as "name w h argb..." lines (hex). */
    static void dumpImages(File out) throws Exception {
        YahooPoolImageList l = YahooPoolImageList.loadImages();
        try (PrintWriter w = new PrintWriter(new java.io.OutputStreamWriter(new java.util.zip.GZIPOutputStream(new java.io.FileOutputStream(out)), "UTF-8"))) {
            for (int i = 0; i < l.image.length; i++)
                dump(w, "image" + i, l.image[i]);
            for (int i = 0; i < l.B.length; i++)
                dump(w, "base" + i, l.B[i]);
            Color[] colors = { new Color(0, 168, 168), new Color(18, 18, 18), new Color(214, 214, 194), new Color(200, 40, 60) };
            for (int k = 0; k < colors.length; k++) {
                Image[] base = { l.g, l.h, l.i, l.j, l.k, l.l, l.m, l.n, l.o, l.p };
                for (int b = 0; b < base.length; b++)
                    dump(w, "tint" + k + "_" + b, (Image) call(PoolAimer.class, "tintTableImage", newAimer(), base[b], colors[k]));
                dump(w, "cloth" + k, (Image) call(PoolAimer.class, "createTableBackground", newAimer(), colors[k]));
            }
            dump(w, "cloth_default", (Image) call(PoolAimer.class, "createTableBackground", newAimer(), new Color(45, 109, 43)));
        }
    }

    static PoolAimer aimerForDump;

    static PoolAimer newAimer() throws Exception {
        if (aimerForDump == null) {
            Handler h = new Handler(new Hashtable<String, String>(), false);
            aimerForDump = h.area.poolAimer;
        }
        return aimerForDump;
    }

    static Object call(Class<?> cls, String name, Object target, Object... args) throws Exception {
        for (java.lang.reflect.Method m : cls.getDeclaredMethods())
            if (m.getName().equals(name) && m.getParameterCount() == args.length) {
                m.setAccessible(true);
                return m.invoke(target, args);
            }
        throw new NoSuchMethodException(name);
    }

    static void dump(PrintWriter w, String name, Image image) throws Exception {
        int iw = image.getWidth(null), ih = image.getHeight(null);
        int[] px = new int[iw * ih];
        new java.awt.image.PixelGrabber(image, 0, 0, iw, ih, px, 0, iw).grabPixels();
        StringBuilder sb = new StringBuilder(name + " " + iw + " " + ih);
        for (int v : px)
            sb.append(' ').append(Integer.toHexString(v));
        w.println(sb);
    }

    static Object get(Object o, String field) throws Exception {
        Class<?> cls = o.getClass();
        while (cls != null) {
            try {
                Field f = cls.getDeclaredField(field);
                f.setAccessible(true);
                return f.get(o);
            }
            catch (NoSuchFieldException e) {
                cls = cls.getSuperclass();
            }
        }
        throw new NoSuchFieldException(field);
    }

    static void set(Object o, String field, Object value) throws Exception {
        Class<?> cls = o.getClass();
        while (cls != null) {
            try {
                Field f = cls.getDeclaredField(field);
                f.setAccessible(true);
                f.set(o, value);
                return;
            }
            catch (NoSuchFieldException e) {
                cls = cls.getSuperclass();
            }
        }
        throw new NoSuchFieldException(field);
    }

    /** The table: a PoolAreaHandler + PoolHandler that does for the drawing what YahooPoolTable does (the shooter's view). */
    static class Handler implements PoolAreaHandler, PoolHandler {
        final Pool pool;
        final PoolArea area;
        final boolean small;
        final YahooPoolTable stubTable = new YahooPoolTable();
        StringBuilder log = new StringBuilder();
        boolean n = true;

        Handler(Hashtable<String, String> props, boolean small) throws Exception {
            this.small = small;
            stubTable.applet = applet;
            PoolTableOptions options = new PoolTableOptions(applet);
            pool = (Pool) options.makeGame(props, this);
            if (pool.getSetup() instanceof NineBallSetup) {
                // the rack shuffle uses Math.random: use the unshuffled rack (C#: MathRandom = 0)
                YIPoint[] init = (YIPoint[]) get(pool.getSetup(), "initPos");
                set(pool.getSetup(), "rackPos", init.clone());
            }
            area = new PoolArea(this);
            area.setBackColor();
            area.poolAimer.setTableColor(new Color(45, 109, 43));
            area.setTableColor(new Color(45, 109, 43));
        }

        void note(String s) { log.append(s).append(';'); }

        // ---- PoolAreaHandler ----
        public boolean cueActive() { return area.cueSprite != null && area.cueSprite.wk(); }
        public void Fd(String s) { note("Fd:" + s); }
        public boolean get_n() { return n; }
        public Vector<IBall> getBallInPlayArea() { return pool.getBallInPlayArea(); }
        public YRectangle getBounceArea() { return (YRectangle) pool.getProperty("OUT_OF_BOUNCE_AREA"); }
        public YIPoint getCenterPoint() { return (YIPoint) pool.getProperty("CENTER_POINT"); }
        public YRectangle getInArea() { return (YRectangle) pool.getProperty("IN_AREA"); }
        public int getLinearFriction() { return pool.getIntProperty("linearFriction"); }
        public int getMySitIndex() { return pool.m_turn; }
        public Obstacle[] getObstacles() { return (Obstacle[]) pool.getProperty("OBSTACLES"); }
        public YRectangle getPlayArea() { return (YRectangle) pool.getProperty("PLAY_AREA_BALLS"); }
        public YRectangle getPocketArea() { return (YRectangle) pool.getProperty("OUT_OF_POCKET_AREA"); }
        public Pool getPool() { return pool; }
        public Object getProperty(String name) { return pool.getProperty(name); }
        public int getRotationFriction() { return pool.getIntProperty("rotationFriction"); }
        public int getSideRotationFriction() { return pool.getIntProperty("sideRotationFriction"); }
        public int getSitCount() { return !pool.training ? 2 : 1; }
        public Slot[] getSlots() { return (Slot[]) pool.getProperty("SLOTS"); }
        public void handleColl(int i) { }
        public boolean haveInitTimePorMove() { return pool.getIntProperty("INIT_TIME_PER_MOVE") > 0; }
        public void Hd() { note("Hd"); }
        public boolean isMyTurn() { return pool.isSameTurn(getMySitIndex()); }
        public boolean isSmallWidows() { return small; }
        public String lookupString(int i) { return applet.lookupString(i); }
        public void reset() { note("reset"); }
        public void set_n(boolean value) { n = value; }
        public void setSlot(int l1) {
            note("setSlot:" + l1);
        }
        public void strike() { note("strike"); }
        public SitContainer Sz(int i) {
            // a real seat panel, emptied (its port belongs to the table window), with a fixed size
            SitContainer s = new SitContainer(Color.black, Color.red, 1, 80, stubTable, i, true);
            int w = SIT_WIDTH, h = SIT_HEIGHT;
            while (s.components.size() > 0)
                s.removeChildObject(s.components.elementAt(0));
            try {
                set(s, "width1", w);
                set(s, "height1", h);
            }
            catch (Exception e) {
                throw new RuntimeException(e);
            }
            note("sit" + i + ":" + w + "x" + h);
            return s;
        }
        public void updatePB(int index, int x, int y) {
            note("updatePB:" + index + "," + x + "," + y);
            pool.doUpdatePB(pool.m_turn, index, x, y);
        }

        // ---- PoolHandler / GameHandler (what YahooPoolTable does with the area) ----
        public void handleStart() {
            area.xc();
            area.yc();
            if (isMyTurn())
                Jd();
            else
                Id();
            area.swapArrow(pool.m_turn);
            area.vc(pool.nj());
            int i1;
            if ((i1 = pool.getSetup().Uo()) != -1) {
                area.vc(-1);
                area.qc(pool.m_turn, i1);
            }
        }
        public void handleStartTick(int time) { }
        public void handleStop(YData data) { }
        public void handleStopTick() { }
        public void handleUpdateStatus(boolean flag) { }
        public void Ad() { }
        public void Bd(int i) { area.vc(i); }
        public void handleFirtsColl(IBall ball) { }
        public void handleIterate() { }
        public void handleSetPos(int i1, int j1, int k1, int l1, YIVector v, Vel vel) {
            YVector r = new YVector();
            if (v != null)
                r.setCoords(PoolMath.yintToFloat(v.a), PoolMath.yintToFloat(v.b));
            else
                r.setCoords(0.0F, 0.0F);
            area.fc(i1, j1, k1, l1, r, vel);
        }
        public void handleShiftFromIntersect() { }
        public void handleStopMoving() { }
        public void handleUpdateCue(int i) { }
        public void handleUpdateEnglish(int i) { }
        public void kd(int i) { }
        public void logState(String s) { }
        public void nd(YData d) { }
        public void qd(IBall b) { area.hc(b); }
        public void rd() { area.gc(); }
        public void Sc() {
            area.xc();
            area.yc();
            area.activate();
            area.swapArrow(pool.m_turn);
            area.vc(pool.nj());
            if (pool.getSetup().ap())
                area.wc();
            int i1;
            if ((i1 = pool.getSetup().Uo()) != -1) {
                area.vc(-1);
                area.qc(pool.m_turn, i1);
            }
            if (!pool.training)
                if (isMyTurn())
                    Jd();
                else
                    Id();
        }
        public void selectSlot(int i) { area.sc(i); }
        public void td() { area.xc(); }
        public String Xc(int i) { return "X"; }
        public void xd(int i) { }
        public void zd(int i1, boolean flag) {
            area.swapArrow(i1);
            if (pool.getSetup().ap())
                area.wc();
            int j1;
            if ((j1 = pool.getSetup().Uo()) != -1) {
                area.vc(-1);
                area.qc(i1, j1);
            }
            if (isMyTurn())
                Jd();
            else
                Id();
            if (!pool.training) {
                int k1 = pool.getIntProperty("INIT_TIME_PER_MOVE");
                if (k1 > 0) {
                    if (pool.getAimStateInit())
                        k1 = 180;
                    area.lblTime.setCaption(Formater.formatTimer(k1));
                }
            }
        }

        void Jd() {
            area.oc();
            if (pool.isRunning()) {
                area.activate();
                area.yc();
                int i1 = pool.getSetup().Uo();
                if (i1 != -1)
                    area.cueSprite.Tk(((YIPoint) pool.getBall(i1)).toYVector());
                area.cueSprite.setChanged(false);
                area.english.setChanged(false);
            }
            Hd();
        }

        void Id() {
            area.deactivate();
            if (!pool.isRunning() || pool.getCurrentState() != 0)
                area.hideCue();
        }
    }

    static final int SIT_WIDTH = 120, SIT_HEIGHT = 24;

    static class Scene {
        Handler handler;
        YahooComponent panel;
    }

    static Hashtable<String, String> props(String... kv) {
        Hashtable<String, String> h = new Hashtable<String, String>();
        for (int i = 0; i < kv.length; i += 2)
            h.put(kv[i], kv[i + 1]);
        return h;
    }

    static Scene build(String scene, YahooContainer c) throws Exception {
        Scene s = new Scene();
        if (scene.startsWith("pool_editor") || scene.startsWith("pool_cuecontrol") || scene.startsWith("pool_selecttype")) {
            c.setBackColor(new Color(0x88aeb2));
            if (scene.startsWith("pool_editor")) {
                TableColorEditor e = new TableColorEditor(null);
                set(e, "visible", true);
                set(e, "c", false);
                s.panel = e;
                c.addChildObject(e, 10, 0, 0, 1, 1, 0, 0, 6, 6, 6, 6);
            }
            else if (scene.startsWith("pool_cuecontrol")) {
                CueControlEditor e = new CueControlEditor(null);
                set(e, "visible", true);
                set(e, "c", false);
                s.panel = e;
                c.addChildObject(e, 10, 0, 0, 1, 1, 0, 0, 6, 6, 6, 6);
            }
            else {
                c.addChildObject(new YahooComponent(320, 200), 1, 1, 0, 0);
            }
            return s;
        }
        Hashtable<String, String> p;
        if (scene.startsWith("pool_9ball"))
            p = props("nineBallGame", "");
        else if (scene.startsWith("pool_training"))
            p = props("training", "");
        else
            p = props("timer", "30");
        s.handler = new Handler(p, scene.startsWith("pool_small"));
        c.addChildObject(s.handler.area, 1, 1, 0, 0);
        return s;
    }

    static final float[][] ROLL = new float[16][];
    static {
        for (int i = 0; i < 16; i++)
            ROLL[i] = new float[] { (i % 5 - 2) * 2.5F, (i % 3 - 1) * 3.5F };
    }

    /** Fixes the random highlight offsets (Java Math.random) so both sides draw the same. */
    static void fixRolls(PoolArea area) throws Exception {
        BallSprite[] sprites = (BallSprite[]) get(area, "ballSprite");
        for (int i = 0; i < sprites.length; i++)
            sprites[i].e.setCoords(ROLL[i % 16][0], ROLL[i % 16][1]);
    }

    static void send(YahooContainer c, int id, int x, int y, int mods) {
        c.mb(new Event(c, System.currentTimeMillis(), id, x, y, 0, mods));
    }

    static void paintNow(YahooContainer c) throws Exception {
        c.invalidate();
        c.vb();
        Thread.sleep(400);
    }

    static void act(String scene, YahooContainer c, Scene s) throws Exception {
        if (scene.startsWith("pool_selecttype")) {
            final YahooPoolTable stub = new YahooPoolTable();
            stub.applet = applet;
            new SelectTypeDialog(stub, c);
            c.vb();
            return;
        }
        if (s.panel != null) {
            if (scene.equals("pool_editor_drag")) {
                int x = s.panel.getWorldLeft(c), y = s.panel.getWorldTop(c);
                send(c, Event.MOUSE_DOWN, x + 54 + 100, y + 61, 0);
                send(c, Event.MOUSE_DRAG, x + 54 + 31, y + 62, 0);
                send(c, Event.MOUSE_UP, x + 54 + 31, y + 62, 0);
            }
            if (scene.equals("pool_editor_color"))
                ((TableColorEditor) s.panel).setColor(new Color(200, 40, 60));
            if (scene.equals("pool_cuecontrol_drag")) {
                int x = s.panel.getWorldLeft(c), y = s.panel.getWorldTop(c);
                send(c, Event.MOUSE_DOWN, x + 70 + 40, y + 87, 0);
                send(c, Event.MOUSE_UP, x + 70 + 40, y + 87, 0);
                send(c, Event.MOUSE_DOWN, x + 70 + 90, y + 112, 0);
                send(c, Event.MOUSE_UP, x + 70 + 90, y + 112, 0);
                ((CueControlEditor) s.panel).setValues(20, 60, 1200, 2500);
            }
            return;
        }
        Handler h = s.handler;
        PoolArea area = h.area;
        if (scene.startsWith("pool_color_")) {
            Color col = scene.equals("pool_color_aqua") ? new Color(0, 168, 168)
                : scene.equals("pool_color_black") ? new Color(18, 18, 18)
                : scene.equals("pool_color_ivory") ? new Color(214, 214, 194) : new Color(200, 40, 60);
            area.poolAimer.setTableColor(col);
            area.setTableColor(col);
        }
        h.pool.setup();
        h.pool.setRunning(true);
        if (scene.startsWith("pool_training"))
            area.zc();
        fixRolls(area);
        paintNow(c);
        int ax = area.poolAimer.getWorldLeft(c), ay = area.poolAimer.getWorldTop(c);
        IBall white = h.pool.getBall(0);
        float wx = white.getYIntX(), wy = white.getYIntY();
        if (scene.startsWith("pool_aim") || scene.equals("pool_power") || scene.equals("pool_english")) {
            // grab the cue 60 px from the ball and drag it round so that the shot goes just above ball 1
            float dx = wx - 275F, dy = wy - 148F;
            float len = (float) Math.sqrt(dx * dx + dy * dy);
            dx /= len;
            dy /= len;
            int px = ax + (int) (wx + dx * 60F), py = ay + (int) (wy + dy * 60F);
            IBall target = h.pool.getBall(1);
            float tx = target.getYIntX() - wx, ty = target.getYIntY() - 9F - wy;
            float tl = (float) Math.sqrt(tx * tx + ty * ty);
            int qx = ax + (int) (wx - tx / tl * 70F), qy = ay + (int) (wy - ty / tl * 70F);
            send(c, Event.MOUSE_DOWN, px, py, 0);
            send(c, Event.MOUSE_DRAG, (px + qx) / 2, (py + qy) / 2, 0);
            send(c, Event.MOUSE_DRAG, qx, qy, 0);
            send(c, Event.MOUSE_UP, qx, qy, 0);
            if (scene.equals("pool_aim_white"))
                area.poolAimer.setGhostStyle(1);
            if (scene.equals("pool_aim_green"))
                area.poolAimer.setGhostStyle(2);
            if (scene.equals("pool_aim_red"))
                area.poolAimer.setGhostStyle(3);
            if (scene.equals("pool_aim_rail")) {
                // aim away from the rack: the guide runs to the rail
                send(c, Event.MOUSE_DOWN, qx, qy, 0);
                send(c, Event.MOUSE_DRAG, ax + (int) (wx + 40F), ay + (int) (wy + 25F), 0);
                send(c, Event.MOUSE_UP, ax + (int) (wx + 40F), ay + (int) (wy + 25F), 0);
            }
            if (scene.equals("pool_power")) {
                // right-drag the cue backwards: pulls it and fills the power bar (not released)
                paintNow(c);
                float bx = (wx + (qx - ax)) / 2F - wx, by = (wy + (qy - ay)) / 2F - wy;
                float bl = (float) Math.sqrt(bx * bx + by * by);
                int rx = ax + (int) (wx + bx / bl * 50F), ry = ay + (int) (wy + by / bl * 50F);
                send(c, Event.MOUSE_DOWN, rx, ry, 4);
                send(c, Event.MOUSE_DRAG, rx + (int) (bx / bl * 30F), ry + (int) (by / bl * 30F), 4);
                send(c, Event.MOUSE_DRAG, rx + (int) (bx / bl * 75F), ry + (int) (by / bl * 75F), 4);
            }
            if (scene.equals("pool_english")) {
                int ex = area.english.getWorldLeft(c), ey = area.english.getWorldTop(c);
                send(c, Event.MOUSE_DOWN, ex + 2 + 23 + 9, ey + 20 + 23 - 6, 0);
                send(c, Event.MOUSE_DRAG, ex + 2 + 23 + 10, ey + 20 + 23 - 5, 0);
                send(c, Event.MOUSE_UP, ex + 2 + 23 + 10, ey + 20 + 23 - 5, 0);
            }
        }
        if (scene.equals("pool_ballinhand") || scene.equals("pool_placed")) {
            int bx = ax + (int) wx, by = ay + (int) wy;
            send(c, Event.MOUSE_DOWN, bx, by, 0);
            send(c, Event.MOUSE_DRAG, bx - 20, by - 25, 0);
            send(c, Event.MOUSE_DRAG, bx - 40, by - 50, 0);
            if (scene.equals("pool_placed"))
                send(c, Event.MOUSE_UP, bx - 40, by - 50, 0);
        }
        if (scene.equals("pool_called")) {
            h.pool.type0 = 1024;
            h.pool.type1 = 2048;
            h.Bd(1024);
            h.pool.selectedSlotIndex = 2;
            h.selectSlot(2);
        }
    }
}
