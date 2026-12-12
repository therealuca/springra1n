# springra1n

Restart SpringBoard on a jailbroken iPhone or iPad from Windows over USB.

springra1n shows the connected device’s name and model, then uses SSH to request a respring.

## Requirements

- A Windows PC with [Apple Devices](https://support.apple.com/en-gb/108643) Or [iTunes (From the website NOT MS STORE)](https://www.apple.com/itunes/) and the [Windows OpenSSH Client](https://learn.microsoft.com/en-us/windows-server/administration/openssh/openssh_install_firstuse?pivots=windows-11&tabs=gui) installed.
- An already-jailbroken iPhone or iPad (Unsure for iPod Touch) with an active SSH server and an SSH account (Default user is root and pass is alpine)
- A Lightning cable or USB-C cable (Depending on your device)

## Getting started

1. Download and run `springra1n.exe`.
2. Plug in your iPhone or iPad, unlock it, and tap **Trust** if prompted.
3. Select your device and choose its SSH server.

   | SSH server | Device port |
   | --- | ---: |
   | palera1n built-in SSH | `44` |
   | OpenSSH | `22` |

4. Open **SSH settings** to check the username and password or enter a custom port. You can leave the password blank to use your existing OpenSSH key.
5. Click **Respring device** and check the device for the SpringBoard restart.

## Troubleshooting

- **Device missing:** Open Apple Devices or iTunes (depending on which one you have), confirm it recognises the device, then click **Refresh** in springra1n.
- **SSH connection refused:** Check that the jailbreak and its SSH server are active and that you selected the port the device uses.
- **SSH sign-in rejected:** Check the username, password, or SSH key configured for the device.

A respring restarts the iOS home-screen interface. Your device needs an active jailbreak before you connect it.
Filter files
