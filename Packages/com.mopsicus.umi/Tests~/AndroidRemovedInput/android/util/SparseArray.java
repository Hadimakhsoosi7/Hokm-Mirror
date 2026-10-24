package android.util;
public class SparseArray<T> {
 private final java.util.Map<Integer,T> data = new java.util.HashMap<>();
 public T get(int id) { return data.get(id); }
 public void append(int id, T item) { data.put(id,item); }
 public void remove(int id) { data.remove(id); }
}
