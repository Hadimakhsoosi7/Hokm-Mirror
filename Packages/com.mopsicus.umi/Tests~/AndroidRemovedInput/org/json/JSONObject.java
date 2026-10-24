package org.json;
public class JSONObject {
 public String getString(String key) { return "SET_READ_ONLY"; }
 public boolean getBoolean(String key) { return false; }
 public JSONObject(String json) {}
}
