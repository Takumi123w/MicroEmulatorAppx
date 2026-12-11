package org.microemu.cldc.download;

import java.io.IOException;

/**
 * download://http://host/file: the game asks for a file over HTTP. The part after "download://" is
 * fetched with the normal HTTP connection, so the game can read the bytes and save them itself.
 */
public class Connection extends org.microemu.cldc.http.Connection {

    public Connection() {
    }

    public javax.microedition.io.Connection openConnection(String name, int mode, boolean timeouts) throws IOException {
        String prefix = "download://";
        String http = name.startsWith(prefix) ? name.substring(prefix.length()) : name;
        return super.openConnection(http, mode, timeouts);
    }
}
