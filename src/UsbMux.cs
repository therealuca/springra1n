using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

internal sealed class UsbDevice
{
    internal readonly int Id;
    internal readonly string Serial;
    internal string Name { get; private set; }
    internal string ProductType { get; private set; }
    internal DateTime InfoCheckedAt { get; private set; }

    internal UsbDevice(int id, string serial)
    {
        Id = id;
        Serial = serial;
    }

    internal void ReadInfo(UsbDevice previous)
    {
        InfoCheckedAt = DateTime.UtcNow;
        if (previous != null)
        {
            Name = previous.Name;
            ProductType = previous.ProductType;
        }
        try
        {
            using (var client = UsbMux.ConnectService(this, 62078))
            {
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 1500;
                NetworkStream stream = client.GetStream();
                ProductType = GetValue(stream, "ProductType") ?? ProductType;
                Name = GetValue(stream, "DeviceName") ?? Name;
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (XmlException) { }
    }

    private static string GetValue(Stream stream, string key)
    {
        byte[] data = UsbMux.Serialize(new XElement("dict",
            UsbMux.Pair("Label", Program.AppName), UsbMux.Pair("Request", "GetValue"), UsbMux.Pair("Key", key)));
        var writer = new BinaryWriter(stream);
        writer.Write(IPAddress.HostToNetworkOrder(data.Length));
        writer.Write(data);
        writer.Flush();

        var reader = new BinaryReader(stream);
        int length = IPAddress.NetworkToHostOrder(reader.ReadInt32());
        if (length <= 0 || length > 1024 * 1024)
            throw new IOException("The device returned an invalid information response.");

        var value = UsbMux.Value(UsbMux.ReadPlist(reader, length), "Value");
        if (value == null || value.Name != "string" || String.IsNullOrWhiteSpace(value.Value))
            return null;
        string text = String.Concat(value.Value.Where(character => !Char.IsControl(character))).Trim();
        return text.Length == 0 ? null : text;
    }
}

internal static class UsbMux
{
    private const int ServicePort = 27015;
    private const int HeaderSize = 16;
    private const int PlistMessage = 8;
    private const int RequestTag = 1;

    internal static IList<UsbDevice> Devices()
    {
        using (var client = OpenService())
        {
            XElement reply = Request(client, "ListDevices");
            var devices = Value(reply, "DeviceList");
            if (devices == null || devices.Name != "array")
                throw new IOException("Apple’s USB service did not return a device list.");

            var connected = new List<UsbDevice>();
            foreach (var device in devices.Elements("dict"))
            {
                XElement properties = Value(device, "Properties");
                if ((string)Value(properties, "ConnectionType") != "USB")
                    continue;

                int id;
                string serial = (string)Value(properties, "SerialNumber");
                if (int.TryParse((string)Value(device, "DeviceID"), out id) &&
                    id > 0 && !String.IsNullOrWhiteSpace(serial))
                    connected.Add(new UsbDevice(id, serial));
            }
            return connected;
        }
    }

    internal static TcpClient Connect(string serial, int port)
    {
        var device = Devices().FirstOrDefault(item => item.Serial == serial);
        if (device == null)
            throw new IOException("The selected device was disconnected. Reconnect it over USB.");

        return ConnectService(device, port, true);
    }

    internal static TcpClient ConnectService(UsbDevice device, int port, bool ssh = false)
    {
        var client = OpenService();
        try
        {
            int networkPort = ((port & 255) << 8) | (port >> 8);
            var reply = Request(client, "Connect", Pair("DeviceID", device.Id), Pair("PortNumber", networkPort));
            int result;
            if (!int.TryParse((string)Value(reply, "Number"), out result))
                throw new IOException("Apple’s USB service returned an invalid connection result.");
            if (result != 0)
            {
                if (!ssh)
                    throw new IOException("Device information is unavailable over USB.");
                throw new IOException(String.Format("Could not open SSH port {0} over USB (Apple USB error {1}). Check the port and make sure SSH is running on the device.", port, result));
            }

            client.ReceiveTimeout = 0;
            client.SendTimeout = 0;
            return client;
        }
        catch
        {
            client.Close();
            throw;
        }
    }

    private static TcpClient OpenService()
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            Task connection = client.ConnectAsync(IPAddress.Loopback, ServicePort);
            if (!connection.Wait(2500))
                throw new TimeoutException();
            client.ReceiveTimeout = 3500;
            client.SendTimeout = 3500;
            client.NoDelay = true;
            return client;
        }
        catch (Exception ex)
        {
            client.Close();
            throw new IOException("Apple’s USB service is unavailable. Install or open Apple Devices, then reconnect your device.", ex);
        }
    }

    private static XElement Request(TcpClient client, string message, params object[] fields)
    {
        var dictionary = new XElement("dict",
            Pair("MessageType", message), Pair("ClientVersionString", Program.AppName + " 1.0"),
            Pair("ProgName", Program.AppName), Pair("kLibUSBMuxVersion", 3), fields);
        byte[] body = Serialize(dictionary);

        NetworkStream stream = client.GetStream();
        var writer = new BinaryWriter(stream);
        writer.Write(HeaderSize + body.Length);
        writer.Write(1);
        writer.Write(PlistMessage);
        writer.Write(RequestTag);
        writer.Write(body);
        writer.Flush();

        var reader = new BinaryReader(stream);
        int length = reader.ReadInt32();
        int version = reader.ReadInt32();
        int type = reader.ReadInt32();
        int tag = reader.ReadInt32();
        if (length <= HeaderSize || length > 1024 * 1024 || version != 1 || type != PlistMessage || tag != RequestTag)
            throw new IOException("Apple’s USB service returned an unexpected response.");

        return ReadPlist(reader, length - HeaderSize);
    }

    internal static byte[] Serialize(XElement dictionary)
    {
        return Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
            new XElement("plist", new XAttribute("version", "1.0"), dictionary));
    }

    internal static XElement ReadPlist(BinaryReader reader, int bodyLength)
    {
        byte[] response = reader.ReadBytes(bodyLength);
        if (response.Length != bodyLength)
            throw new IOException("Apple’s USB service closed the connection early.");

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using (var xml = XmlReader.Create(new MemoryStream(response), settings))
        {
            XElement result = XElement.Load(xml).Element("dict");
            if (result == null)
                throw new IOException("Apple’s USB service returned an invalid response.");
            return result;
        }
    }

    internal static object[] Pair(string key, object value)
    {
        return new object[] { new XElement("key", key), new XElement(value is int ? "integer" : "string", value) };
    }

    internal static XElement Value(XElement dictionary, string key)
    {
        if (dictionary == null)
            return null;
        var name = dictionary.Elements("key").FirstOrDefault(item => item.Value == key);
        return name == null ? null : name.ElementsAfterSelf().FirstOrDefault();
    }
}
