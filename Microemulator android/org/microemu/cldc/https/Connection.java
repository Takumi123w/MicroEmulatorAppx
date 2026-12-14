package org.microemu.cldc.https;

/**
 * Connector.open("https:...") support. The URL is opened by the http implementation, which already
 * handles https URLs through HttpURLConnection; this class only reports the protocol correctly.
 */
public class Connection extends org.microemu.cldc.http.Connection {

	public String getProtocol() {
		return "https";
	}
}
