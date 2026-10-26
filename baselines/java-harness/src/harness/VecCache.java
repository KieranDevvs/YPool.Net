package harness;

import java.io.DataOutputStream;
import java.io.IOException;
import java.lang.reflect.Field;

/**
 * Reads the hidden cos/sin/abs cache and dirty flags of YIVector (po) / YVector (po2).
 * These caches carry state between ticks (and have stale-cache quirks), so they are
 * part of the physics state and must be reproduced by the C# port.
 */
public final class VecCache {
	private final Field cos, sin, abs, angleChanged, absChanged;
	private final boolean isFloat;

	public VecCache(Class<?> vecClass, String absName) {
		try {
			cos = f(vecClass, "cos"); sin = f(vecClass, "sin"); abs = f(vecClass, absName);
			angleChanged = f(vecClass, "angleChanged"); absChanged = f(vecClass, "absChanged");
			isFloat = cos.getType() == float.class;
		} catch (Exception e) { throw new RuntimeException(e); }
	}

	private static Field f(Class<?> c, String n) throws NoSuchFieldException {
		Field x = c.getDeclaredField(n);
		x.setAccessible(true);
		return x;
	}

	private int bits(Field fl, Object v) throws IllegalAccessException {
		return isFloat ? Float.floatToRawIntBits(fl.getFloat(v)) : fl.getInt(v);
	}

	public void write(DataOutputStream o, Object v) throws IOException {
		try {
			o.writeInt(bits(cos, v)); o.writeInt(bits(sin, v)); o.writeInt(bits(abs, v));
			o.writeByte((angleChanged.getBoolean(v) ? 1 : 0) | (absChanged.getBoolean(v) ? 2 : 0));
		} catch (IllegalAccessException e) { throw new RuntimeException(e); }
	}

	public String text(Object v) {
		try {
			return String.format("%08x/%08x/%08x/%d", bits(cos, v), bits(sin, v), bits(abs, v),
					(angleChanged.getBoolean(v) ? 1 : 0) | (absChanged.getBoolean(v) ? 2 : 0));
		} catch (IllegalAccessException e) { throw new RuntimeException(e); }
	}
}
