using Windows.Devices.Bluetooth;

namespace DeviceFlow.Models;

/// <summary>The kind of device, used to group devices on screen and choose their icon.</summary>
public enum DeviceType
{
    Audio,
    Keyboard,
    Mouse,
    GameController,
    Phone,
    Printer,
    Computer,
    Other,
}

/// <summary>Labels, icons and grouping order for each <see cref="DeviceType"/>, and how to detect the type.</summary>
public static class DeviceTypes
{
    // Segoe MDL2 / Fluent icon characters
    public const string BluetoothGlyph = "";
    public const string PrinterGlyph = "";

    /// <summary>The heading shown above this group of devices.</summary>
    public static string GroupLabel(DeviceType type) => type switch
    {
        DeviceType.Audio => "Headphones & speakers",
        DeviceType.Keyboard => "Keyboards",
        DeviceType.Mouse => "Mice",
        DeviceType.GameController => "Game controllers",
        DeviceType.Phone => "Phones",
        DeviceType.Printer => "Printers",
        DeviceType.Computer => "Computers",
        _ => "Other devices",
    };

    /// <summary>Groups appear in the order of the enum.</summary>
    public static int Order(DeviceType type) => (int)type;

    public static string Glyph(DeviceType type) => type switch
    {
        DeviceType.Audio => "",
        DeviceType.Keyboard => "",
        DeviceType.Mouse => "",
        DeviceType.GameController => "",
        DeviceType.Phone => "",
        DeviceType.Printer => PrinterGlyph,
        DeviceType.Computer => "",
        _ => BluetoothGlyph,
    };

    /// <summary>Type of a classic Bluetooth device, from the class it reports.</summary>
    public static DeviceType FromClassOfDevice(BluetoothClassOfDevice? cod)
    {
        if (cod == null) return DeviceType.Other;
        return cod.MajorClass switch
        {
            BluetoothMajorClass.AudioVideo => DeviceType.Audio,
            BluetoothMajorClass.Phone => DeviceType.Phone,
            BluetoothMajorClass.Computer => DeviceType.Computer,
            BluetoothMajorClass.Imaging => DeviceType.Printer,
            BluetoothMajorClass.Peripheral => cod.MinorClass switch
            {
                BluetoothMinorClass.PeripheralJoystick or BluetoothMinorClass.PeripheralGamepad => DeviceType.GameController,
                // Bits 6 and 7 of the class say "keyboard" and "pointing device".
                _ => (cod.RawValue & 0x40) != 0 ? DeviceType.Keyboard
                   : (cod.RawValue & 0x80) != 0 ? DeviceType.Mouse
                   : DeviceType.Other,
            },
            _ => DeviceType.Other,
        };
    }

    /// <summary>Type of a Bluetooth Low Energy device, from the appearance it reports.</summary>
    public static DeviceType FromAppearance(BluetoothLEAppearance? appearance)
    {
        if (appearance == null) return DeviceType.Other;

        if (appearance.Category == BluetoothLEAppearanceCategories.HumanInterfaceDevice)
        {
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Keyboard) return DeviceType.Keyboard;
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Mouse) return DeviceType.Mouse;
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Gamepad ||
                appearance.SubCategory == BluetoothLEAppearanceSubcategories.Joystick) return DeviceType.GameController;
            return DeviceType.Other;
        }
        if (appearance.Category == BluetoothLEAppearanceCategories.Phone) return DeviceType.Phone;
        if (appearance.Category == BluetoothLEAppearanceCategories.Computer) return DeviceType.Computer;
        return DeviceType.Other;
    }
}
