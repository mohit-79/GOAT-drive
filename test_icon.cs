using System;
using System.IO;
using System.Drawing;

class Test
{
    static void Main()
    {
        try
        {
            string path = @"C:\Users\mohit\OneDrive\Desktop\1D-google\goat.ico";
            Icon ic = new Icon(path);
            Console.WriteLine("Icon loaded successfully! Size: " + ic.Width + "x" + ic.Height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAILED TO LOAD ICON: " + ex.ToString());
        }
    }
}
