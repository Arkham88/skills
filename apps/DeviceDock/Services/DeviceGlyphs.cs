using Windows.Devices.Bluetooth;

namespace DeviceDock.Services;

/// <summary>Picks a Segoe MDL2 / Fluent icon for a device.</summary>
public static class DeviceGlyphs
{
    public const string Bluetooth = "";
    public const string Headphones = "";
    public const string Keyboard = "";
    public const string Mouse = "";
    public const string Gamepad = "";
    public const string Phone = "";
    public const string Computer = "";
    public const string Printer = "";
    public const string Devices = "";

    public static string ForClassic(BluetoothClassOfDevice? cod)
    {
        if (cod == null) return Bluetooth;
        return cod.MajorClass switch
        {
            BluetoothMajorClass.AudioVideo => Headphones,
            BluetoothMajorClass.Phone => Phone,
            BluetoothMajorClass.Computer => Computer,
            BluetoothMajorClass.Imaging => Printer,
            BluetoothMajorClass.Peripheral => cod.MinorClass switch
            {
                BluetoothMinorClass.PeripheralJoystick or BluetoothMinorClass.PeripheralGamepad => Gamepad,
                _ => PeripheralFromRawValue(cod.RawValue),
            },
            _ => Bluetooth,
        };
    }

    // The keyboard / pointing-device bits of a peripheral's class of device (bits 6 and 7).
    private static string PeripheralFromRawValue(uint raw)
    {
        bool keyboard = (raw & 0x40) != 0, pointer = (raw & 0x80) != 0;
        return keyboard ? Keyboard : pointer ? Mouse : Devices;
    }

    public static string ForLowEnergy(BluetoothLEAppearance? appearance)
    {
        if (appearance == null) return Bluetooth;

        if (appearance.Category == BluetoothLEAppearanceCategories.HumanInterfaceDevice)
        {
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Keyboard) return Keyboard;
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Mouse) return Mouse;
            if (appearance.SubCategory == BluetoothLEAppearanceSubcategories.Gamepad ||
                appearance.SubCategory == BluetoothLEAppearanceSubcategories.Joystick) return Gamepad;
            return Devices;
        }
        if (appearance.Category == BluetoothLEAppearanceCategories.Phone) return Phone;
        if (appearance.Category == BluetoothLEAppearanceCategories.Computer) return Computer;
        return Bluetooth;
    }
}
