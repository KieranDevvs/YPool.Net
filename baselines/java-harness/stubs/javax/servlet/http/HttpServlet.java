package javax.servlet.http;
import javax.servlet.*;
public abstract class HttpServlet {
  private ServletConfig cfg;
  public void init(ServletConfig c) throws ServletException { cfg = c; init(); }
  public void init() throws ServletException {}
  public void destroy() {}
  public String getInitParameter(String n){ return cfg==null?null:cfg.getInitParameter(n); }
  public ServletContext getServletContext(){ return cfg==null?null:cfg.getServletContext(); }
}
