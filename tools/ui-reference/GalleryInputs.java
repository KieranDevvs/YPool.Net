import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.lang.reflect.Field;
import javax.imageio.ImageIO;
import y.controls.*;
import y.utils.*;

/**
 * Input widget scenes (text boxes, combo boxes, check boxes, radio buttons, arrows) built with the real Java
 * classes and screenshotted (run under Xvfb with fonts.conf). GalleryInputsTests builds the same scenes in C#.
 *
 * The text box caret blinks on a real-time timer thread, so scenes that show a focused box stop its blink timer
 * and force the caret phase (freeze) before the screenshot.
 *
 * Usage: java GalleryInputs <out dir> <scene>...
 */
public class GalleryInputs {
    static final String LONG_TEXT = "This line of text is much longer than the box that shows it";
    static final String[] TABLE_COLORS = { "Classic", "Aqua", "Apricot", "Azure", "Berry", "Black", "Blush",
            "Bronze", "Cerise", "Charcoal", "Cherry", "Copper", "Coral", "Crimson", "Denim", "Emerald", "Forest",
            "Fuchsia", "Gold", "Indigo" };

    static YahooComponent[] w = new YahooComponent[16];

    public static void main(String[] args) throws Exception {
        Robot robot = new Robot();
        for (int i = 1; i < args.length; i++) {
            String scene = args[i];
            Frame frame = new Frame(scene);
            frame.setUndecorated(true);
            Processor processor = new Processor(frame);
            YahooContainer c = processor.defaultContainer;
            build(scene, c, processor.timerHandler);
            frame.pack();
            frame.setLocation(0, 0);
            frame.setVisible(true);
            Thread.sleep(700);
            act(scene, c);
            Thread.sleep(600);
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

    /** Row r of a single left-aligned column, 4 px margins. */
    static void row(YahooControl c, YahooComponent comp, int r) {
        c.addChildObject(comp, 18, 0, 0, 1, 1, 0, r, 4, 4, 4, 4);
    }

    static void build(String scene, YahooContainer c, TimerEngine t) {
        // Text-box scenes are only grey, white and black; a coloured background keeps them above the
        // blank-scene guard (more than 3 colours).
        if (scene.equals("inputs_typed") || scene.equals("inputs_focused") || scene.equals("inputs_caret")
                || scene.equals("inputs_scrolled"))
            c.setBackColor(new Color(0x88aeb2));
        switch (scene) {
            case "inputs_text": {
                w[0] = new YahooTextBox(t, 100);
                row(c, w[0], 0);
                YahooTextBox hello = new YahooTextBox(t, "Hello world", 100);
                row(c, hello, 1);
                YahooTextBox off = new YahooTextBox(t, "Disabled", 100);
                off.setEnabled(false);
                row(c, off, 2);
                YahooTextBox colored = new YahooTextBox(t, "Yellow box", 100);
                colored.setBackColor(new Color(0xffffcc));
                colored.setForeColor(new Color(0x000080));
                row(c, colored, 3);
                YahooTextBox longer = new YahooTextBox(t, LONG_TEXT, 120);
                row(c, longer, 4);
                row(c, new YahooNumericTextBox(t, "30", 20), 5);
                YahooControl say = new YahooControl();
                YahooLabel lblSay = new YahooLabel("Say:");
                lblSay.setBackColor(new Color(0xccccff));
                say.addChildObject(lblSay, 1, 1, 0, 0);
                say.addChildObject(new YahooTextBox(t, 200), 1, 1, 1, 0, false);
                row(c, say, 6);
                break;
            }
            case "inputs_typed": {
                w[0] = new YahooTextBox(t, 150);
                row(c, w[0], 0);
                w[1] = new YahooNumericTextBox(t, "", 20);
                row(c, w[1], 1);
                break;
            }
            case "inputs_selection": {
                w[0] = new YahooTextBox(t, "Select part of this", 150);
                row(c, w[0], 0);
                w[1] = new YahooTextBox(t, "Drag to select text", 150);
                row(c, w[1], 1);
                w[2] = new YahooTextBox(t, LONG_TEXT, 150);
                row(c, w[2], 2);
                break;
            }
            case "inputs_focused": {
                w[0] = new YahooTextBox(t, 150);
                row(c, w[0], 0);
                w[1] = new YahooTextBox(t, "Not focused", 150);
                row(c, w[1], 1);
                break;
            }
            case "inputs_caret": {
                w[0] = new YahooTextBox(t, "Caret in the middle", 150);
                row(c, w[0], 0);
                break;
            }
            case "inputs_scrolled": {
                w[0] = new YahooTextBox(t, LONG_TEXT, 120);
                row(c, w[0], 0);
                w[1] = new YahooTextBox(t, LONG_TEXT, 120);
                row(c, w[1], 1);
                break;
            }
            case "inputs_combo": {
                YahooComboBox privacy = new YahooComboBox(t);
                privacy.setText("Public");
                privacy.setText("Protected");
                privacy.setText("Private");
                row(c, privacy, 0);
                YahooComboBox off = new YahooComboBox(t);
                off.setText("Public");
                off.setText("Protected");
                off.setText("Private");
                off.setEnabled(false);
                row(c, off, 1);
                YahooComboBox ghost = new YahooComboBox(t);
                ghost.setText("White");
                ghost.setText("Green");
                ghost.setText("Red");
                ghost.setText("Ghost");
                ghost.fn(3);
                row(c, ghost, 2);
                YahooComboBox colored = new YahooComboBox(t);
                colored.nc(Color.black, new Color(0x999966), new Color(0xcccc99), Color.black, Color.white, Color.darkGray);
                colored.setText("Classic");
                colored.setText("Aqua");
                row(c, colored, 3);
                break;
            }
            case "inputs_combo_open": {
                YahooComboBox privacy = new YahooComboBox(t);
                privacy.setText("Public");
                privacy.setText("Protected");
                privacy.setText("Private");
                w[0] = privacy;
                row(c, privacy, 0);
                row(c, new YahooComponent(120, 60), 1);
                break;
            }
            case "inputs_combo_scroll": {
                row(c, new YahooComponent(140, 240), 0);
                YahooComboBox colors = new YahooComboBox(t);
                for (String s : TABLE_COLORS)
                    colors.setText(s);
                colors.fn(16);
                w[0] = colors;
                row(c, colors, 1);
                break;
            }
            case "inputs_checks": {
                w[0] = new YahooCheckBox("Sound", null, true);
                row(c, w[0], 0);
                w[1] = new YahooCheckBox("Small Windows");
                row(c, w[1], 1);
                YahooCheckBox rated = new YahooCheckBox("Rated", null, true);
                rated.setEnabled(false);
                row(c, rated, 2);
                YahooCheckBox off = new YahooCheckBox("Allow Force Forfeit");
                off.setEnabled(false);
                row(c, off, 3);
                w[2] = new YahooCheckBox("Pressed");
                row(c, w[2], 4);
                YahooCheckBox colored = new YahooCheckBox("Ignore", null, true);
                colored.setBackColor(new Color(0x88aeb2));
                row(c, colored, 5);
                break;
            }
            case "inputs_radios": {
                YahooCheckBox training = new YahooCheckBox("8-Ball Training", null, true);
                row(c, training, 0);
                YahooCheckBox nine = new YahooCheckBox("9-Ball Training", training, false);
                row(c, nine, 1);
                w[0] = new YahooCheckBox("8-Ball", nine, false);
                row(c, w[0], 2);
                YahooCheckBox nineGame = new YahooCheckBox("9-Ball", (YahooCheckBox) w[0], false);
                nineGame.setEnabled(false);
                row(c, nineGame, 3);
                YahooCheckBox none = new YahooCheckBox("None", null, true);
                row(c, none, 4);
                w[1] = new YahooCheckBox("Weak", none, false);
                row(c, w[1], 5);
                row(c, new YahooCheckBox("Strong", (YahooCheckBox) w[1], false), 6);
                break;
            }
            case "inputs_arrows": {
                YahooControl strip = new YahooControl();
                strip.setBackColor(new Color(0x2d6d2b));
                for (int d = 0; d < 4; d++) {
                    ArrowControl a = new ArrowControl(d, 14, 20);
                    a.setVisible(true);
                    strip.addChildObject(a, 10, 0, 0, 1, 1, d, 0, 4, 4, 4, 0);
                }
                ArrowControl aim = new ArrowControl(2, 10, 20);
                aim.setForeColor(Color.red);
                aim.setVisible(true);
                strip.addChildObject(aim, 10, 0, 0, 1, 1, 4, 0, 4, 4, 4, 0);
                ArrowControl hidden = new ArrowControl(1, 14, 20);
                strip.addChildObject(hidden, 10, 0, 0, 1, 1, 5, 0, 4, 4, 4, 4);
                ArrowControl big = new ArrowControl(0, 31, 31);
                big.setVisible(true);
                strip.addChildObject(big, 10, 0, 0, 1, 1, 6, 0, 4, 4, 4, 4);
                row(c, strip, 0);
                break;
            }
        }
    }

    static void send(YahooContainer c, int id, int x, int y, int key, int mods) {
        c.mb(new Event(c, System.currentTimeMillis(), id, x, y, key, mods));
    }

    static int wx(YahooContainer c, YahooComponent comp) {
        return comp.getWorldLeft(c);
    }

    static int wy(YahooContainer c, YahooComponent comp) {
        return comp.getWorldTop(c);
    }

    /** Clicks at (dx, dy) inside comp. */
    static void click(YahooContainer c, YahooComponent comp, int dx, int dy) {
        send(c, Event.MOUSE_DOWN, wx(c, comp) + dx, wy(c, comp) + dy, 0, 0);
        send(c, Event.MOUSE_UP, wx(c, comp) + dx, wy(c, comp) + dy, 0, 0);
    }

    static void type(YahooContainer c, String s) {
        for (int i = 0; i < s.length(); i++)
            send(c, Event.KEY_PRESS, 0, 0, s.charAt(i), 0);
    }

    static void key(YahooContainer c, int key, int mods, int times) {
        for (int i = 0; i < times; i++)
            send(c, Event.KEY_ACTION, 0, 0, key, mods);
    }

    static void focusCanvas(YahooContainer c) {
        c.mb(new Event(c, Event.GOT_FOCUS, null));
    }

    /** Stops the box's blink timer and forces the caret phase. */
    static void freeze(YahooComponent box, boolean on) throws Exception {
        Field timer = YahooTextBox.class.getDeclaredField("selfTimer");
        timer.setAccessible(true);
        ((TimerEntry) timer.get(box)).stop();
        Thread.sleep(50);
        Field cursor = YahooTextBox.class.getDeclaredField("cursorOn");
        cursor.setAccessible(true);
        cursor.setBoolean(box, on);
        box.invalidate();
    }

    static void act(String scene, YahooContainer c) throws Exception {
        switch (scene) {
            case "inputs_typed": {
                focusCanvas(c);
                click(c, w[1], 5, 5);
                type(c, "456");
                click(c, w[0], 5, 5);
                type(c, "Hi th´ere!!");
                send(c, Event.KEY_PRESS, 0, 0, Event.BACK_SPACE, 0);
                key(c, Event.LEFT, 0, 2);
                type(c, "~n");
                freeze(w[0], true);
                break;
            }
            case "inputs_selection": {
                focusCanvas(c);
                click(c, w[2], 5, 5);
                key(c, Event.END, 0, 1);
                key(c, Event.HOME, Event.SHIFT_MASK, 1);
                click(c, w[0], 5, 5);
                key(c, Event.END, 0, 1);
                key(c, Event.LEFT, Event.SHIFT_MASK, 4);
                int x = wx(c, w[1]), y = wy(c, w[1]) + 5;
                send(c, Event.MOUSE_DOWN, x + 12, y, 0, 0);
                send(c, Event.MOUSE_DRAG, x + 40, y, 0, 0);
                send(c, Event.MOUSE_DRAG, x + 70, y, 0, 0);
                send(c, Event.MOUSE_UP, x + 70, y, 0, 0);
                freeze(w[1], true);
                break;
            }
            case "inputs_focused": {
                focusCanvas(c);
                click(c, w[0], 5, 5);
                freeze(w[0], true);
                freeze(w[1], false);
                break;
            }
            case "inputs_caret": {
                focusCanvas(c);
                click(c, w[0], 50, 5);
                freeze(w[0], true);
                break;
            }
            case "inputs_scrolled": {
                focusCanvas(c);
                click(c, w[1], 5, 5);
                key(c, Event.END, 0, 1);
                type(c, " more");
                key(c, Event.LEFT, 0, 40);
                freeze(w[1], true);
                break;
            }
            case "inputs_combo_open": {
                YahooComboBox combo = (YahooComboBox) w[0];
                YahooComponent arrow = combo.ycc_f;
                click(c, arrow, 7, 7);
                YahooComponent list = combo.h;
                send(c, Event.MOUSE_MOVE, wx(c, list) + 20, wy(c, list) + 20, 0, 0);
                break;
            }
            case "inputs_combo_scroll": {
                YahooComboBox combo = (YahooComboBox) w[0];
                click(c, combo.ycc_f, 7, 7);
                YahooComponent list = combo.h;
                int bar = wx(c, list) + list.getWidth() - 6;
                int top = wy(c, list);
                send(c, Event.MOUSE_DOWN, bar, top + 100, 0, 0);
                send(c, Event.MOUSE_DRAG, bar, top + 130, 0, 0);
                send(c, Event.MOUSE_UP, bar, top + 130, 0, 0);
                send(c, Event.MOUSE_MOVE, wx(c, list) + 20, top + 50, 0, 0);
                break;
            }
            case "inputs_checks": {
                click(c, w[0], 5, 5);
                click(c, w[1], 30, 5);
                send(c, Event.MOUSE_DOWN, wx(c, w[2]) + 5, wy(c, w[2]) + 5, 0, 0);
                break;
            }
            case "inputs_radios": {
                click(c, w[0], 5, 5);
                click(c, w[0], 5, 5);
                send(c, Event.MOUSE_DOWN, wx(c, w[1]) + 5, wy(c, w[1]) + 5, 0, 0);
                break;
            }
        }
        c.vb();
    }
}
