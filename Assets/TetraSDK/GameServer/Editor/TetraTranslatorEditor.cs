using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using UnityEditor;
using UnityEngine;
[CustomEditor(typeof(TranslatorConfig))]
public class TetraTranslatorEditor : Editor
{
    int selectedTableIndex;
    string[] tables = new string[0];
    Excel xls;
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        serializedObject.Update();
        TranslatorConfig translatorConfig = (TranslatorConfig)target;

        if (xls == null && GUILayout.Button("Open .xlsx"))
        {
            var path = UnityEditor.EditorUtility.OpenFilePanel("test", "", ".xlsx");
            xls = ExcelHelper.LoadExcel(path);

            tables = xls.Tables.Select(i => i.TableName).ToArray();

            //for (int i = 0; i < excelTable.NumberOfColumns; i++)
            //{
            //    for (int j = 0; j < excelTable.NumberOfRows; j++)
            //    {
            //        var row = excelTable.GetValue(i, j);

            //        Debug.Log(i + ":" + j + " " + row);
            //    }
            //}
        }


        if (xls != null)
        {
            if (GUILayout.Button("Close"))
            {
                selectedTableIndex = 0;
                xls = null;
            }

            selectedTableIndex = EditorGUILayout.Popup(selectedTableIndex, tables);

            if (GUILayout.Button("Replace"))
            {
                var table = xls.Tables[selectedTableIndex];
                int rows = table.NumberOfRows;
                translatorConfig.items.Clear();
                if (rows > 1)
                {
                    for (int rowN = 2; rowN < rows; rowN++)
                    {

                        var key = GetValueByCulumnName(table, "Key", rowN);

                        if (!string.IsNullOrEmpty(key))
                        {
                            var item = new TranslatorConfig.Item();
                            item.key = key;
                            item.text = new Tetra.Data.LString()
                            {
                                Farsi = GetValueByCulumnName(table, "Fa", rowN),
                                Arabic = GetValueByCulumnName(table, "Ar", rowN),
                                English = GetValueByCulumnName(table, "En", rowN),
                                Russian = GetValueByCulumnName(table, "Ru", rowN),
                                Deutsch = GetValueByCulumnName(table, "De", rowN),
                                French = GetValueByCulumnName(table, "Fr", rowN),
                                Spanish = GetValueByCulumnName(table, "Es", rowN),
                            };

                            translatorConfig.items.Add(item);
                        }

                    }
                }

            }

            if (GUI.changed)
                UnityEditor.EditorUtility.SetDirty(translatorConfig);
        }
    }

    public static string GetValueByCulumnName(ExcelTable excelTable, string culumnName, int rowNumber)
    {
        int NumberOfColumns = excelTable.NumberOfColumns;

        for (int c = 1; c < NumberOfColumns; c++)
        {
            var item = excelTable.GetCell(1, c);
            if (item != null)
            {
                if (item.Value.Equals(culumnName, System.StringComparison.OrdinalIgnoreCase))
                {
                    var cell = excelTable.GetCell(rowNumber, c);

                    if (cell != null)
                        return cell.Value;
                }
            }
        }
        return null;
    }
}
