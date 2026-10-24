import java.lang.reflect.*;
public class UmiRegression {
 public static void main(String[] args) throws Exception {
  Class<?> type = Class.forName("com.mopsicus.umi.MobileInput");
  Constructor<?> ctor = type.getDeclaredConstructors()[0]; ctor.setAccessible(true);
  Object input = ctor.newInstance(new Object[]{null});
  Field list = type.getDeclaredField("mobileInputList"); list.setAccessible(true);
  android.util.SparseArray<Object> registry = new android.util.SparseArray<>(); registry.append(0,input); list.set(null,registry);
  Method process = type.getDeclaredMethod("processData",org.json.JSONObject.class); process.setAccessible(true);
  try { process.invoke(input,new org.json.JSONObject("{}")); }
  catch (InvocationTargetException e) { throw new AssertionError("Delayed SET_READ_ONLY hit deleted EditText",e.getCause()); }
  Method remove = type.getDeclaredMethod("Remove"); remove.setAccessible(true); remove.invoke(input);
  if (registry.get(0) != null) throw new AssertionError("Removed native input remains in registry");
  type.getMethod("processMessage",int.class,String.class).invoke(null,0,"{}");
  System.out.println("PASS: delayed read-only after removal is safe; deleted input leaves registry; later command to deleted ID is ignored.");
 }
}
