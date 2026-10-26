package harness;

import java.lang.reflect.Proxy;

/** No-op handler proxy: mirrors the server, whose PoolHandler methods are stubs. */
public final class Handlers {
	@SuppressWarnings("unchecked")
	public static <T> T noop(Class<T> iface) {
		return (T) Proxy.newProxyInstance(iface.getClassLoader(),
				new Class<?>[] { iface }, (proxy, m, args) -> {
					Class<?> r = m.getReturnType();
					if (m.getName().equals("toString"))
						return "NoopHandler";
					if (m.getName().equals("hashCode"))
						return System.identityHashCode(proxy);
					if (m.getName().equals("equals"))
						return proxy == args[0];
					if (r == boolean.class) return false;
					if (r == int.class) return 0;
					if (r == long.class) return 0L;
					if (r == float.class) return 0f;
					if (r == double.class) return 0d;
					if (r == byte.class) return (byte) 0;
					if (r == short.class) return (short) 0;
					if (r == char.class) return (char) 0;
					return null;
				});
	}
}
