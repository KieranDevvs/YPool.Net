import java.awt.*;

/** Prints AWT FontMetrics for the logical fonts, as the applet's canvases saw them (run with fonts.conf). */
public class FontGolden {
    public static void main(String[] args) {
        String[] families = {"Dialog", "SansSerif", "Serif", "Monospaced", "DialogInput"};
        Toolkit tk = Toolkit.getDefaultToolkit();
        System.out.println("# family style size ascent descent leading height maxAdvance | widths of chars 32..591");
        for (String family : families)
            for (int style = 0; style < 4; style++)
                for (int size = 6; size <= 30; size++) {
                    @SuppressWarnings("deprecation")
                    FontMetrics fm = tk.getFontMetrics(new Font(family, style, size));
                    StringBuilder sb = new StringBuilder();
                    sb.append(family).append(' ').append(style).append(' ').append(size).append(' ')
                      .append(fm.getAscent()).append(' ').append(fm.getDescent()).append(' ')
                      .append(fm.getLeading()).append(' ').append(fm.getHeight()).append(' ')
                      .append(fm.getMaxAdvance()).append(" |");
                    for (char c = 32; c < 592; c++)
                        sb.append(' ').append(fm.charWidth(c));
                    System.out.println(sb);
                }
        // Strings: kerning/ligatures must not apply (Java AWT metrics sum the advances).
        @SuppressWarnings("deprecation")
        FontMetrics fm = tk.getFontMetrics(new Font("Dialog", 0, 13));
        for (String s : new String[] {"AVATAR WAVE To", "Who is Watching", "fi fl ffi", "Table"})
            System.out.println("string Dialog 0 13 " + fm.stringWidth(s) + " " + s);
    }
}
