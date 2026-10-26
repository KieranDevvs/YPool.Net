import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import javax.imageio.ImageIO;
import y.controls.*;
import y.utils.*;

/**
 * List scenes (YahooListBox, YahooList, scroll bars, header, rating squares, AvatarList) built with the real Java
 * classes and screenshotted (run under Xvfb with fonts.conf). The C# tests build the same scenes
 * (GalleryListsTests) and compare.
 *
 * Usage: java GalleryLists <out dir> <scene>...
 */
public class GalleryLists {
    static final Color RATING_RED = new Color(200, 48, 48);
    static final Color RATING_ORANGE = new Color(248, 162, 96);
    static final Color RATING_PURPLE = new Color(152, 100, 200);
    static final Color RATING_BLUE = new Color(96, 152, 200);
    static final Color RATING_GRAY = new Color(160, 160, 160);
    static final Color RATING_GREEN = new Color(96, 152, 96);
    static final int PROVISIONAL = -32768;

    /** Name, rating, table ("" none), avatar, friend, admin flags. */
    static final Object[][] PLAYERS = {
        { "pool_shark77", 1854, "12", 3, false, 0 },
        { "eightball_eddie", PROVISIONAL, "", 0, false, 0 },
        { "minnesota_fats", 2210, "7", 5, false, 0 },
        { "cue_ball_kate", 1520, "12", 1, true, 0 },
        { "jdoe1999", 1350, "", 2, false, 0 },
        { "bankshot", 1240, "3", 4, false, 0 },
        { "rackem_up", PROVISIONAL, "", 6, false, 0 },
        { "Sharpshooter", 1990, "7", 7, false, 0 },
        { "lucky_break", 1105, "", 0, false, 1 },
        { "cornerpocket", 1612, "3", 2, false, 0 },
        { "zz_top_spin", 1450, "", 3, false, 0 },
        { "kitchen_rail", PROVISIONAL, "21", 5, true, 0 },
    };

    static final String[] CHAT = {
        "pool_shark77: anyone up for a game of 8-ball?",
        "minnesota_fats: sure, table 7 is open, come and sit down and we will rack them up",
        "cue_ball_kate: hi all",
        "jdoe1999: gg",
        "bankshot: does anybody know how to put english on the cue ball in this version of the game?",
        "rackem_up: lol",
    };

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

    /** A 16x16 round face with transparent corners, coloured by n. */
    static Image avatar(int n) {
        int[] pixels = avatarPixels(n);
        BufferedImage img = new BufferedImage(16, 16, BufferedImage.TYPE_INT_ARGB);
        img.setRGB(0, 0, 16, 16, pixels, 0, 16);
        return img;
    }

    static int[] avatarPixels(int n) {
        int[] p = new int[256];
        int face = 0xff000000 | ((n * 53 + 80) & 255) << 16 | ((n * 97 + 40) & 255) << 8 | ((n * 31 + 150) & 255);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++) {
                int dx = 2 * x - 15, dy = 2 * y - 15;
                int v;
                if (dx * dx + dy * dy > 225)
                    v = 0;
                else if (dx * dx + dy * dy > 169)
                    v = 0xff000000;
                else if ((y == 5 || y == 6) && (x == 5 || x == 10))
                    v = 0xff000000;
                else if (y == 11 && x >= 5 && x <= 10)
                    v = 0xff800000;
                else
                    v = face;
                p[y * 16 + x] = v;
            }
        return p;
    }

    static Image[] avatars() {
        Image[] a = new Image[8];
        for (int i = 0; i < a.length; i++)
            a[i] = avatar(i);
        return a;
    }

    static Color ratingColor(int rating) {
        if (rating == PROVISIONAL)
            return RATING_GRAY;
        if (rating >= 2100)
            return RATING_RED;
        if (rating >= 1800)
            return RATING_ORANGE;
        if (rating >= 1500)
            return RATING_PURPLE;
        if (rating >= 1300)
            return RATING_BLUE;
        if (rating >= 1200)
            return RATING_GRAY;
        return RATING_GREEN;
    }

    /** y.yutils.RatingSort for a rating-milestones room (reverse = true, useProvisionalColor = false). */
    static class GalleryRatingSort extends ListItemSort {
        public int compare(ListItem item, ListItem item1) {
            Id id = (Id) item.obj;
            Id id1 = (Id) item1.obj;
            int i = item.ay();
            int result;
            if (i == 0) {
                if (item.color != item1.color)
                    result = item.color != Color.blue ? 1 : -1;
                else if (item.rating != item1.rating)
                    result = item.rating <= item1.rating ? 1 : -1;
                else
                    result = id.name.compareTo(id1.name);
            } else {
                int k = stringToRating(item.colls[i]);
                int l = stringToRating(item1.colls[i]);
                result = k != l ? (k <= l ? -1 : 1) : 0;
            }
            if (i == 1)
                result *= -1;
            if (result == 0) {
                if (item.index == item1.index)
                    return 0;
                return item.index <= item1.index ? -1 : 1;
            }
            return result;
        }

        public void setValue(ListItem item, int value, Object obj) {
            item.rating = value;
        }

        int stringToRating(String str) {
            if (str.equals("") || str.equals("provisional"))
                return -1;
            return Integer.parseInt(str);
        }
    }

    /** CustomYahooGamesApplet.createIdList(true, rows) in a rating-milestones room. */
    static YahooListBox playerList(int rows) {
        YahooListBox result = new YahooListBox(rows, 240, 3, 0, new GalleryRatingSort(), true, true, true, avatars());
        result.setCell(0, "Name");
        result.setProportionalColLeft(1, 0.5D);
        result.setCell(1, "Rtng");
        result.setProportionalColLeft(2, 0.34999999999999998D);
        result.setCell(2, "Tbl");
        result.setBackColor(Color.white);
        result.setForeColor(Color.black);
        result.header.setForeColor(Color.black);
        for (int k = 1; k < 3; k++)
            result.it(k, true);
        return result;
    }

    /** What the room does as players enter, change rating and join tables. */
    static void fillPlayers(YahooListBox list) {
        for (Object[] p : PLAYERS) {
            String name = (String) p[0];
            Id id = new Id(name, name);
            id.avatar = (Integer) p[3];
            id.idListItem = list.add(name, id);
            if ((Boolean) p[4])
                list.setColor(Color.blue, id.idListItem);
            int rating = (Integer) p[1];
            id.rating = rating;
            list.putRatingSquare(ratingColor(rating), id.idListItem, 0);
            id.str = rating != PROVISIONAL ? Integer.toString(rating) : "provisional";
            list.setCell(id.str, id.idListItem, 1);
            list.putAvatarSquare(id.avatar, id.idListItem, 0);
            if (((String) p[2]).length() > 0)
                list.setCell((String) p[2], id.idListItem, 2);
            if ((Integer) p[5] != 0)
                list.update(id.idListItem, (Integer) p[5], null);
        }
    }

    static YahooListBox chatList() {
        YahooListBox list = new YahooListBox(6, 380, 1, -1, null, false, false, true, avatars());
        list.ht(true);
        return list;
    }

    static void fillChat(YahooListBox list) {
        for (int i = 0; i < CHAT.length; i++) {
            String line = CHAT[i];
            int colon = line.indexOf(':');
            Id id = new Id(line.substring(0, colon), line.substring(0, colon));
            id.avatar = i;
            list.append(id, line.substring(colon + 2), i == 2 ? Color.blue : list.getForeColor());
        }
        list.append("*** kitchen_rail joined the room", new Color(0x808080));
    }

    static void build(String scene, YahooContainer c) {
        if (scene.startsWith("lists_players")) {
            YahooListBox list = playerList(8);
            c.addChildObject(list, 0, 0, 4);
            fillPlayers(list);
        } else if (scene.startsWith("lists_chat")) {
            YahooListBox list = chatList();
            c.addChildObject(list, 0, 0, 4);
            fillChat(list);
        } else if (scene.startsWith("lists_plain")) {
            YahooListBox list = new YahooListBox();
            c.addChildObject(list, 0, 0, 4);
            for (Object[] p : PLAYERS)
                list.add((String) p[0]);
        } else if (scene.startsWith("lists_avatars")) {
            AvatarList list = new AvatarList(16 * 4);
            c.addChildObject(list, 0, 0, 4);
            for (int i = 0; i < 8; i++)
                list.add(new YahooImage(avatar(i)));
        }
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

    static int wx(YahooComponent comp, YahooContainer c) {
        return comp.getWorldLeft(c);
    }

    static int wy(YahooComponent comp, YahooContainer c) {
        return comp.getWorldTop(c);
    }

    static void act(String scene, YahooContainer c) {
        YahooComponent first = (YahooComponent) c.components.elementAt(0);
        if (first instanceof YahooListBox) {
            YahooListBox list = (YahooListBox) first;
            _cls44 view = list.ylb_D;
            YahooComponent canvas = view.c123;
            YahooComponent bar = view.a123;
            int cx = wx(canvas, c), cy = wy(canvas, c);
            int bx = wx(bar, c), by = wy(bar, c);
            if (scene.equals("lists_players_sorted")) {
                // Sort by rating, then select the fourth row.
                int hx = wx(list.header, c), hy = wy(list.header, c);
                click(c, hx + list.ylb_n[1] + 5, hy + 4);
                click(c, cx + 20, cy + list.itemHeight * 3 + 2);
            } else if (scene.equals("lists_players_scrolled")) {
                // Two clicks on the down arrow, select a row, then hold the down arrow.
                click(c, bx + 7, by + bar.height - 5);
                click(c, bx + 7, by + bar.height - 5);
                click(c, cx + 60, cy + list.itemHeight * 2 + 3);
                send(c, Event.MOUSE_DOWN, bx + 7, by + bar.height - 5);
            } else if (scene.equals("lists_players_paged")) {
                // A page down on the track, then sort by table and select the last row.
                click(c, bx + 7, by + bar.height - 20);
                int hx = wx(list.header, c), hy = wy(list.header, c);
                click(c, hx + list.ylb_n[2] + 5, hy + 4);
                click(c, cx + 5, cy + canvas.height - 3);
            } else if (scene.equals("lists_chat_more")) {
                // More lines once laid out (wrapped as they arrive).
                list.append("*** Sharpshooter joined the room", new Color(0x808080));
                Id id = new Id("Sharpshooter", "Sharpshooter");
                id.avatar = 7;
                list.append(id, "hello everyone, who wants to play a rated game of nine-ball with me tonight?");
            } else if (scene.equals("lists_chat_dragged")) {
                // Drag the thumb to the top: the list stops following, so a new line doesn't scroll it.
                int y0 = by + bar.height - 15 - 10;
                send(c, Event.MOUSE_DOWN, bx + 7, y0);
                send(c, Event.MOUSE_DRAG, bx + 7, y0 - 15);
                send(c, Event.MOUSE_DRAG, bx + 7, y0 - 80);
                send(c, Event.MOUSE_UP, bx + 7, y0 - 80);
                list.append("rackem_up: still there?");
            } else if (scene.equals("lists_plain_selected")) {
                // Two lines down, select the second visible row, then double click the fourth.
                click(c, bx + 7, by + bar.height - 5);
                click(c, bx + 7, by + bar.height - 5);
                click(c, cx + 5, cy + list.itemHeight + 2);
                int y3 = cy + list.itemHeight * 3 + 2;
                send(c, Event.MOUSE_DOWN, cx + 5, y3);
                when -= 700;
                send(c, Event.MOUSE_UP, cx + 5, y3);
                when -= 900;
                send(c, Event.MOUSE_DOWN, cx + 5, y3);
                send(c, Event.MOUSE_UP, cx + 5, y3);
            }
        } else if (first instanceof AvatarList) {
            AvatarList list = (AvatarList) first;
            _cls126 inner = (_cls126) list.components.elementAt(3);
            YahooComponent bar = inner.a123;
            int bx = wx(bar, c), by = wy(bar, c);
            YahooComponent canvas = inner.c123;
            int cx = wx(canvas, c), cy = wy(canvas, c);
            if (scene.equals("lists_avatars_selected")) {
                click(c, cx + 5, cy + 16 * 2 + 4);
                // A page down on the track.
                click(c, bx + 7, by + bar.height - 18);
                click(c, cx + 8, cy + 16 * 3 + 8);
            }
        }
        c.vb();
    }
}
