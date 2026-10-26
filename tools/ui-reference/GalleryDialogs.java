import java.applet.Applet;
import java.applet.AppletContext;
import java.applet.AppletStub;
import java.applet.AudioClip;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.io.InputStream;
import java.io.PrintStream;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.net.URL;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.*;
import javax.imageio.ImageIO;
import y.controls.*;
import y.po.PoolTableOptions;
import y.po.YahooPool;
import y.utils.*;
import y.ycontrols.*;
import y.ydialogs.*;
import y.yutils.*;

/**
 * The room's dialogs and frames (OptionsDialog, InformationFrame + YahooAdmPannel + AvatarImage, PrivateChatFrame,
 * InvitedFrame, AllStarDialog) built with the real Java classes over a YahooPool applet that is not started (its
 * fields set as initProperties would), and screenshotted (run under Xvfb with fonts.conf). The C# tests
 * (GalleryDialogsTests) build the same scenes through RoomApplet and compare.
 *
 * Usage: java GalleryDialogs <out dir> <scene>...
 *        java GalleryDialogs --avatars <out file>   (dumps the 45 AvatarImageList images' pixels as text)
 */
public class GalleryDialogs {
    static final String DICT = Gallery.legacyDictionary();
    static final String PROFILE = "Hi! I play pool most evenings.\nFavourite game: 9-ball.";
    static final int IDLE = 125300;

    /** The applet's page: parameters, and the 180x180 avatar picture for any image URL. */
    static class Stub implements AppletStub, AppletContext {
        final Map<String, String> params = new HashMap<>();
        final java.util.List<String> images = new ArrayList<>();

        public boolean isActive() { return true; }
        public URL getDocumentBase() { return getCodeBase(); }
        public URL getCodeBase() { try { return new URL("http://127.0.0.1/"); } catch (Exception e) { return null; } }
        public String getParameter(String name) { return params.get(name.toLowerCase(Locale.ROOT)); }
        public AppletContext getAppletContext() { return this; }
        public void appletResize(int w, int h) { }
        public AudioClip getAudioClip(URL url) { return null; }
        public Image getImage(URL url) {
            images.add(url.toString());
            BufferedImage img = new BufferedImage(180, 180, BufferedImage.TYPE_INT_ARGB);
            img.setRGB(0, 0, 180, 180, avatarPicture(), 0, 180);
            return img;
        }
        public Applet getApplet(String name) { return null; }
        public Enumeration<Applet> getApplets() { return Collections.emptyEnumeration(); }
        public void showDocument(URL url) { }
        public void showDocument(URL url, String target) { }
        public void showStatus(String status) { }
        public void setStream(String key, InputStream stream) { }
        public InputStream getStream(String key) { return null; }
        public Iterator<String> getStreamKeys() { return Collections.emptyIterator(); }
    }

    /** A deterministic opaque 180x180 picture (the C# test makes the same). */
    static int[] avatarPicture() {
        int[] p = new int[180 * 180];
        for (int y = 0; y < 180; y++)
            for (int x = 0; x < 180; x++)
                p[y * 180 + x] = 0xff000000 | ((x * 7 + y) & 255) << 16 | ((y * 5) & 255) << 8 | (((x + y) * 3) & 255);
        return p;
    }

    static void set(Object o, String name, Object value) throws Exception {
        for (Class<?> k = o.getClass(); k != null; k = k.getSuperclass())
            try {
                Field f = k.getDeclaredField(name);
                f.setAccessible(true);
                f.set(o, value);
                return;
            } catch (NoSuchFieldException e) { }
        throw new NoSuchFieldException(name);
    }

    static Object get(Object o, String name) throws Exception {
        for (Class<?> k = o.getClass(); k != null; k = k.getSuperclass())
            try {
                Field f = k.getDeclaredField(name);
                f.setAccessible(true);
                return f.get(o);
            } catch (NoSuchFieldException e) { }
        throw new NoSuchFieldException(name);
    }

    static Object call(Object o, String name, Class<?>[] types, Object... args) throws Exception {
        for (Class<?> k = o.getClass(); k != null; k = k.getSuperclass())
            try {
                Method m = k.getDeclaredMethod(name, types);
                m.setAccessible(true);
                return m.invoke(o, args);
            } catch (NoSuchMethodException e) { }
        throw new NoSuchMethodException(name);
    }

    /** A YahooPool with the parts of initProperties these classes read (not started: no connection, no login). */
    static YahooPool applet(String... params) throws Exception {
        YahooPool a = new YahooPool();
        Stub stub = new Stub();
        stub.params.put("host", "127.0.0.1");
        for (int i = 0; i + 1 < params.length; i += 2)
            stub.params.put(params[i], params[i + 1]);
        a.setStub(stub);
        a.stringLookuper.read(Files.readAllBytes(Paths.get(DICT)));
        a.tableSettings = new PoolTableOptions(a);
        a.avatars = new AvatarImageList();
        a.chkImFromFriendsOnly = new YahooCheckBox(a.lookupString(0x66500111));
        a.chkDeclineAllInvites = new YahooCheckBox(a.lookupString(0x66500119));
        a.chkShowLinkToYahooMessenger = new YahooCheckBox(a.lookupString(0x66500b4c));
        a.chkShowAllStarMemberShip = new YahooCheckBox(a.lookupString(0x665016b9), null, true);
        a.btnHelp = new YahooButton(a.lookupString(0x66500b4d));
        a.avatarList = new AvatarList(((YahooImageList) a.avatars).image[0].getHeight(null) * 4);
        a.chkProfanityNone = new YahooCheckBox(a.lookupString(0x66500e1b), null, true);
        a.chkProfanityWeak = new YahooCheckBox(a.lookupString(0x66500e1d), a.chkProfanityNone, false);
        a.chkProfanityStrong = new YahooCheckBox(a.lookupString(0x66500e1c), a.chkProfanityWeak, false);
        a.avatar_host = stub.getParameter("avatar_host");
        // CustomYahooGamesApplet: the small-windows check box goes into w (not small windows; Dm() is true).
        YahooCheckBox small = new YahooCheckBox(a.lookupString(0x66500108));
        set(a, "chkSmallWindows", small);
        a.w.addChildObject(small, 1, 1, 0, 0);
        // initProperties makes the room's options dialog, which parents (and so colours) the shared controls.
        set(a, "dlgOptions", new OptionsDialog(a.container, a));
        a.myId = "pool_shark77";
        return a;
    }

    static Id player(String name, String str) {
        Id id = new Id(name, name);
        id.str = str;
        return id;
    }

    static final Class<?>[] ID_STRING_INT = { Id.class, String.class, int.class };

    /** The information frame for minnesota_fats after a ping answer (the delays fixed, as they depend on the clock). */
    static InformationFrame information(YahooPool a) throws Exception {
        Id id = player("minnesota_fats", "2210");
        call(a, "doInformation", ID_STRING_INT, id, PROFILE, IDLE);
        InformationFrame f = a.informationTable.get(id.name);
        a.sendPing(f);
        call(a, "doPingDispatched", new Class<?>[] { String.class }, id.name);
        call(a, "doResponsePing", new Class<?>[] { Id.class }, id);
        f.lblPing.setCaption(id.caption + a.lookupString(0x665000fb) + Formater.formatFloat(140, 1000)
            + a.lookupString(0x665000ea) + Formater.formatFloat(47, 1000) + a.lookupString(0x6650017c));
        return f;
    }

    public static void main(String[] args) throws Exception {
        if (args[0].equals("--avatars")) {
            AvatarImageList list = new AvatarImageList();
            try (PrintStream out = new PrintStream(args[1])) {
                for (Image img : list.image) {
                    int w = img.getWidth(null), h = img.getHeight(null);
                    int[] px = new int[w * h];
                    new java.awt.image.PixelGrabber(img, 0, 0, w, h, px, 0, w).grabPixels();
                    StringBuilder sb = new StringBuilder();
                    sb.append(w).append(' ').append(h);
                    for (int v : px)
                        sb.append(' ').append(Integer.toHexString(v));
                    out.println(sb);
                }
            }
            System.exit(0);
        }
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            Component canvas;
            Runnable done;
            if (scene.equals("dialogs_options") || scene.equals("dialogs_allstar")) {
                Frame frame = new Frame(scene);
                frame.setUndecorated(true);
                Processor processor = new Processor(frame);
                YahooContainer c = processor.defaultContainer;
                c.setBackColor(new Color(0x999966));
                c.addChildObject(new YahooComponent(scene.equals("dialogs_options") ? 560 : 420, scene.equals("dialogs_options") ? 400 : 160), 1, 1, 0, 0);
                frame.pack();
                frame.setLocation(0, 0);
                frame.setVisible(true);
                Thread.sleep(700);
                YahooPool a = applet();
                if (scene.equals("dialogs_options")) {
                    call(a, "notifyFlagsAvatar", new Class<?>[0]);
                    a.avatarList.setCurrentAvatar(2);
                    new OptionsDialog(c, a).show();
                } else {
                    new y.ydialogs.AllStarDialog(a, c, a.lookupString(0x6650169c));
                }
                c.vb(); // dialogs are overlays: they appear with the next repaint
                canvas = c.canvas;
                done = () -> { frame.dispose(); processor.timerHandler.terminate(); };
            } else {
                YahooFrame f;
                if (scene.equals("dialogs_info")) {
                    f = information(applet());
                } else if (scene.equals("dialogs_info_admin")) {
                    YahooPool a = applet();
                    Id me = player("pool_shark77", "1854");
                    me.adminFlags = 1;
                    a.currId = me;
                    f = information(a);
                } else if (scene.equals("dialogs_info_avatar")) {
                    f = information(applet("avatar_host", "avatars.example.com"));
                } else if (scene.equals("dialogs_privatechat")) {
                    YahooPool a = applet();
                    Class<?>[] ss = { String.class, String.class };
                    call(a, "doPrivateChat", ss, "cue_ball_kate", "hi! fancy a game of 8-ball?");
                    @SuppressWarnings("unchecked")
                    PrivateChatFrame pc = ((Hashtable<String, PrivateChatFrame>) get(a, "privateChatTable")).get("cue_ball_kate");
                    YahooTextBox txt = (YahooTextBox) get(pc, "txtMessage");
                    txt.setText("sure, table 7 is free");
                    pc.handleEvent(new Event(txt, 1001, null));
                    call(a, "doPrivateChat", ss, "cue_ball_kate", "great, see you there. I will sit on the left side of the table so you can break");
                    pc.apendMessage("***cue_ball_kate has left of the room", Color.blue);
                    f = pc;
                } else if (scene.equals("dialogs_invited")) {
                    YahooPool a = applet();
                    Hashtable<String, String> props = new Hashtable<>();
                    props.put("rd", "");
                    Table t = new Table(a, 7, props, -1);
                    f = new InvitedFrame(t, player("minnesota_fats", "2210"), a);
                } else {
                    throw new IllegalArgumentException(scene);
                }
                Thread.sleep(700);
                f.container.vb();
                canvas = f.container.canvas;
                YahooFrame ff = f;
                done = () -> ff.dispose();
            }
            Thread.sleep(500);
            Point p = canvas.getLocationOnScreen();
            BufferedImage img = robot.createScreenCapture(new Rectangle(p.x, p.y, canvas.getWidth(), canvas.getHeight()));
            ImageIO.write(img, "png", new File(args[0], scene + ".png"));
            System.out.println(scene + " " + canvas.getWidth() + "x" + canvas.getHeight() + " at " + p.x + "," + p.y);
            done.run();
            Thread.sleep(300);
        }
        System.exit(0);
    }
}
