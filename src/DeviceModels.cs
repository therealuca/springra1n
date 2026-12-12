using System;
using System.Collections.Generic;

internal static class DeviceModels
{
    // ProductType values are shared by firmware metadata and the USB device service.
    // https://theapplewiki.com/wiki/Models
    // https://github.com/doronz88/pymobiledevice3/blob/master/pymobiledevice3/irecv_devices.py
    private static readonly Dictionary<string, string> Names = BuildNames();

    internal static string NameFor(string productType)
    {
        if (String.IsNullOrEmpty(productType))
            return null;

        string name;
        return Names.TryGetValue(productType, out name) ? name : productType;
    }

    private static Dictionary<string, string> BuildNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        Add(names, "iPhone", "iPhone1,1");
        Add(names, "iPhone 3G", "iPhone1,2");
        Add(names, "iPhone 3GS", "iPhone2,1");
        Add(names, "iPhone 4", "iPhone3,1", "iPhone3,2", "iPhone3,3");
        Add(names, "iPhone 4s", "iPhone4,1");
        Add(names, "iPhone 5", "iPhone5,1", "iPhone5,2");
        Add(names, "iPhone 5c", "iPhone5,3", "iPhone5,4");
        Add(names, "iPhone 5s", "iPhone6,1", "iPhone6,2");
        Add(names, "iPhone 6", "iPhone7,2");
        Add(names, "iPhone 6 Plus", "iPhone7,1");
        Add(names, "iPhone 6s", "iPhone8,1");
        Add(names, "iPhone 6s Plus", "iPhone8,2");
        Add(names, "iPhone SE (1st generation)", "iPhone8,4");
        Add(names, "iPhone 7", "iPhone9,1", "iPhone9,3");
        Add(names, "iPhone 7 Plus", "iPhone9,2", "iPhone9,4");
        Add(names, "iPhone 8", "iPhone10,1", "iPhone10,4");
        Add(names, "iPhone 8 Plus", "iPhone10,2", "iPhone10,5");
        Add(names, "iPhone X", "iPhone10,3", "iPhone10,6");
        Add(names, "iPhone XS", "iPhone11,2");
        Add(names, "iPhone XS Max", "iPhone11,4", "iPhone11,6");
        Add(names, "iPhone XR", "iPhone11,8");
        Add(names, "iPhone 11", "iPhone12,1");
        Add(names, "iPhone 11 Pro", "iPhone12,3");
        Add(names, "iPhone 11 Pro Max", "iPhone12,5");
        Add(names, "iPhone SE (2nd generation)", "iPhone12,8");
        Add(names, "iPhone 12 mini", "iPhone13,1");
        Add(names, "iPhone 12", "iPhone13,2");
        Add(names, "iPhone 12 Pro", "iPhone13,3");
        Add(names, "iPhone 12 Pro Max", "iPhone13,4");
        Add(names, "iPhone 13 Pro", "iPhone14,2");
        Add(names, "iPhone 13 Pro Max", "iPhone14,3");
        Add(names, "iPhone 13 mini", "iPhone14,4");
        Add(names, "iPhone 13", "iPhone14,5");
        Add(names, "iPhone SE (3rd generation)", "iPhone14,6");
        Add(names, "iPhone 14", "iPhone14,7");
        Add(names, "iPhone 14 Plus", "iPhone14,8");
        Add(names, "iPhone 14 Pro", "iPhone15,2");
        Add(names, "iPhone 14 Pro Max", "iPhone15,3");
        Add(names, "iPhone 15", "iPhone15,4");
        Add(names, "iPhone 15 Plus", "iPhone15,5");
        Add(names, "iPhone 15 Pro", "iPhone16,1");
        Add(names, "iPhone 15 Pro Max", "iPhone16,2");
        Add(names, "iPhone 16 Pro", "iPhone17,1");
        Add(names, "iPhone 16 Pro Max", "iPhone17,2");
        Add(names, "iPhone 16", "iPhone17,3");
        Add(names, "iPhone 16 Plus", "iPhone17,4");
        Add(names, "iPhone 16e", "iPhone17,5");
        Add(names, "iPhone 17 Pro", "iPhone18,1");
        Add(names, "iPhone 17 Pro Max", "iPhone18,2");
        Add(names, "iPhone 17", "iPhone18,3");
        Add(names, "iPhone Air", "iPhone18,4");
        Add(names, "iPhone 17e", "iPhone18,5");

        Add(names, "iPad (1st generation)", "iPad1,1");
        Add(names, "iPad 2", "iPad2,1", "iPad2,2", "iPad2,3", "iPad2,4");
        Add(names, "iPad mini (1st generation)", "iPad2,5", "iPad2,6", "iPad2,7");
        Add(names, "iPad (3rd generation)", "iPad3,1", "iPad3,2", "iPad3,3");
        Add(names, "iPad (4th generation)", "iPad3,4", "iPad3,5", "iPad3,6");
        Add(names, "iPad Air", "iPad4,1", "iPad4,2", "iPad4,3");
        Add(names, "iPad mini 2", "iPad4,4", "iPad4,5", "iPad4,6");
        Add(names, "iPad mini 3", "iPad4,7", "iPad4,8", "iPad4,9");
        Add(names, "iPad mini 4", "iPad5,1", "iPad5,2");
        Add(names, "iPad Air 2", "iPad5,3", "iPad5,4");
        Add(names, "iPad Pro 9.7-inch", "iPad6,3", "iPad6,4");
        Add(names, "iPad Pro 12.9-inch (1st generation)", "iPad6,7", "iPad6,8");
        Add(names, "iPad (5th generation)", "iPad6,11", "iPad6,12");
        Add(names, "iPad Pro 12.9-inch (2nd generation)", "iPad7,1", "iPad7,2");
        Add(names, "iPad Pro 10.5-inch", "iPad7,3", "iPad7,4");
        Add(names, "iPad (6th generation)", "iPad7,5", "iPad7,6");
        Add(names, "iPad (7th generation)", "iPad7,11", "iPad7,12");
        Add(names, "iPad Pro 11-inch (1st generation)", "iPad8,1", "iPad8,2", "iPad8,3", "iPad8,4");
        Add(names, "iPad Pro 12.9-inch (3rd generation)", "iPad8,5", "iPad8,6", "iPad8,7", "iPad8,8");
        Add(names, "iPad Pro 11-inch (2nd generation)", "iPad8,9", "iPad8,10");
        Add(names, "iPad Pro 12.9-inch (4th generation)", "iPad8,11", "iPad8,12");
        Add(names, "iPad mini (5th generation)", "iPad11,1", "iPad11,2");
        Add(names, "iPad Air (3rd generation)", "iPad11,3", "iPad11,4");
        Add(names, "iPad (8th generation)", "iPad11,6", "iPad11,7");
        Add(names, "iPad (9th generation)", "iPad12,1", "iPad12,2");
        Add(names, "iPad Air (4th generation)", "iPad13,1", "iPad13,2");
        Add(names, "iPad Pro 11-inch (3rd generation)", "iPad13,4", "iPad13,5", "iPad13,6", "iPad13,7");
        Add(names, "iPad Pro 12.9-inch (5th generation)", "iPad13,8", "iPad13,9", "iPad13,10", "iPad13,11");
        Add(names, "iPad Air (5th generation)", "iPad13,16", "iPad13,17");
        Add(names, "iPad (10th generation)", "iPad13,18", "iPad13,19");
        Add(names, "iPad mini (6th generation)", "iPad14,1", "iPad14,2");
        Add(names, "iPad Pro 11-inch (4th generation)", "iPad14,3", "iPad14,4");
        Add(names, "iPad Pro 12.9-inch (6th generation)", "iPad14,5", "iPad14,6");
        Add(names, "iPad Air 11-inch (M2)", "iPad14,8", "iPad14,9");
        Add(names, "iPad Air 13-inch (M2)", "iPad14,10", "iPad14,11");
        Add(names, "iPad Air 11-inch (M3)", "iPad15,3", "iPad15,4");
        Add(names, "iPad Air 13-inch (M3)", "iPad15,5", "iPad15,6");
        Add(names, "iPad (A16)", "iPad15,7", "iPad15,8");
        Add(names, "iPad mini (A17 Pro)", "iPad16,1", "iPad16,2");
        Add(names, "iPad Pro 11-inch (M4)", "iPad16,3", "iPad16,4");
        Add(names, "iPad Pro 13-inch (M4)", "iPad16,5", "iPad16,6");
        Add(names, "iPad Air 11-inch (M4)", "iPad16,8", "iPad16,9");
        Add(names, "iPad Air 13-inch (M4)", "iPad16,10", "iPad16,11");

        Add(names, "iPod touch (1st generation)", "iPod1,1");
        Add(names, "iPod touch (2nd generation)", "iPod2,1");
        Add(names, "iPod touch (3rd generation)", "iPod3,1");
        Add(names, "iPod touch (4th generation)", "iPod4,1");
        Add(names, "iPod touch (5th generation)", "iPod5,1");
        Add(names, "iPod touch (6th generation)", "iPod7,1");
        Add(names, "iPod touch (7th generation)", "iPod9,1");

        return names;
    }

    private static void Add(Dictionary<string, string> names, string model, params string[] identifiers)
    {
        foreach (var id in identifiers)
            names.Add(id, model);
    }
}
