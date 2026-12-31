"""Independent SECS/GEM peer for the e2e tests, driven by one JSON command per line on stdin.

Usage: peer.py host|equipment PORT
Request:  {"op": "send", "args": [1, 3, [1]]}
Response: {"ok": <result>} or {"error": "<message>"}
"""
import json
import os
import sys
import threading

import secsgem.common
import secsgem.gem
import secsgem.hsms
import secsgem.secs.variables as v


def _on_connected(self, _):
    """secsgem 0.3.0 handles messages before it is in the connected state, a fast Select.req is then never answered."""
    self._connected = True
    self._connection_state.connect()
    self._thread.start()
    self.events.fire("connected", {"connection": self})


secsgem.hsms.HsmsProtocol._on_connected = _on_connected


class Peer:
    """Operations shared by both roles."""

    def __init__(self, handler):
        self.handler = handler
        self._lock = threading.Lock()
        self.received = []

    def record(self, name, *values):
        with self._lock:
            self.received.append([name, *values])

    def connect(self):
        self.handler.enable()

    def disconnect(self):
        self.handler.disable()

    def wait_communicating(self):
        return self.handler.waitfor_communicating(5)

    def send(self, stream, function, data=None):
        """Send a message built and decoded by the message definitions of secsgem, returns [name, data]."""
        cls = self.handler.stream_function(stream, function)
        # some definitions leave the W bit out where it is optional, such as S5F3
        cls._is_reply_required = True
        reply = self.handler.send_and_waitfor_response(cls() if data is None else cls(data))
        if reply is None:
            raise TimeoutError(f"no reply to S{stream}F{function}")
        name = f"S{reply.header.stream}F{reply.header.function}"
        return [name, self.handler.settings.streams_functions.decode(reply).get() if reply.header.function else None]

    def events(self):
        """Everything received since the last call."""
        with self._lock:
            res, self.received = self.received, []
            return res


class HostHandler(secsgem.gem.GemHostHandler):
    pass


class Host(Peer):
    def __init__(self, settings):
        super().__init__(HostHandler(settings))
        events = self.handler.events
        events.collection_event_received += lambda d: self.record(
            "event", d["ceid"].get(), d["rptid"].get(), {x["dvid"]: x["value"] for x in d["values"]})
        events.alarm_received += lambda d: self.record("alarm", d["alid"].get(), d["code"].get(), d["text"].get())
        events.terminal_received += lambda d: self.record("terminal", d["terminal"].get(), d["text"].get())
        self.handler.register_stream_function(6, 1, self._on_trace)
        self.handler.register_stream_function(5, 9, self._on_exception)
        for function in (3, 5):
            self.handler.register_stream_function(9, function, lambda _, message: self.record("error", message.header.function))

    def _on_exception(self, handler, message):
        """The package knows the message but has no handler for it."""
        data = self.handler.settings.streams_functions.decode(message)
        self.record("exception", data.EXID.get(), data.EXTYPE.get(), data.EXMESSAGE.get())
        handler.send_response(self.handler.stream_function(5, 10)(), message.header.system)

    def _on_trace(self, handler, message):
        """The package knows the message but has no handler for it."""
        data = self.handler.settings.streams_functions.decode(message)
        self.record("trace", data.TRID.get(), data.SMPLN.get(), data.SV.get())

    def subscribe(self, ceid, dvs, report_id):
        """Define a report, link it and enable the event the way the package does it for its users."""
        self.handler.subscribe_collection_event(ceid, dvs, report_id)


class EquipmentHandler(secsgem.gem.GemEquipmentHandler):
    def __init__(self, settings):
        super().__init__(settings, initial_control_state="HOST_OFFLINE")
        self._mdln, self._softrev = "PyTool", "1.2.3"

        gem = secsgem.gem
        self.status_variables[1] = gem.StatusVariable(1, "State", "", v.String, False)
        self.status_variables[1].value = "IDLE"
        self.status_variables[300] = gem.StatusVariable(300, "Temperature", "C", v.U4, False)
        self.status_variables[300].value = 250
        self.equipment_constants[20] = gem.EquipmentConstant(20, "Speed", 0, 500, 50, "rpm", v.U4, False)
        self.equipment_constants[20].value = 50
        self.data_values["LOT"] = gem.DataValue("LOT", "Lot id", v.String, False)
        self.data_values["LOT"].value = "LOT-1"
        self.data_values["COUNT"] = gem.DataValue("COUNT", "Wafer count", v.U4, False)
        self.data_values["COUNT"].value = 25
        for ceid, name in ((100, "Started"), (101, "Stopped"), (110, "Alarm on"), (111, "Alarm off"), ("DONE", "Done")):
            self.collection_events[ceid] = gem.CollectionEvent(ceid, name, ["LOT", "COUNT"])
        self.alarms[7] = gem.Alarm(7, "Overheat", "Chamber too hot", 4, 110, 111)
        self.remote_commands["START"] = gem.RemoteCommand("START", "Start", ["LOT"], 100)

    def _on_rcmd_START(self, LOT):  # noqa: N802, N803
        self.data_values["LOT"].value = str(LOT)
        self.status_variables[1].value = "RUNNING"


class Equipment(Peer):
    def __init__(self, settings):
        super().__init__(EquipmentHandler(settings))

    def set_alarm(self, alid):
        self.handler.set_alarm(alid)

    def clear_alarm(self, alid):
        self.handler.clear_alarm(alid)

    def trigger(self, ceid):
        self.handler.trigger_collection_events([ceid])

    def control_state(self):
        return str(self.handler.control_state.current)

    def go_local(self):
        self.handler.control_switch_online_local()

    def go_remote(self):
        self.handler.control_switch_online_remote()

    def go_offline(self):
        self.handler.control_switch_offline()

    def go_online(self):
        self.handler.control_switch_online()


def main():
    host = sys.argv[1] == "host"
    settings = secsgem.hsms.HsmsSettings(
        address="127.0.0.1",
        port=int(sys.argv[2]),
        connect_mode=secsgem.hsms.HsmsConnectMode.ACTIVE if host else secsgem.hsms.HsmsConnectMode.PASSIVE,
        device_type=secsgem.common.DeviceType.HOST if host else secsgem.common.DeviceType.EQUIPMENT,
        t3=3,
    )
    peer = (Host if host else Equipment)(settings)
    print(json.dumps({"ok": "ready"}), flush=True)

    for line in sys.stdin:
        request = json.loads(line)
        try:
            response = {"ok": getattr(peer, request["op"])(*request["args"])}
        except Exception as exc:  # pylint: disable=broad-except
            response = {"error": f"{type(exc).__name__}: {exc}"}
        print(json.dumps(response, default=lambda x: list(x) if isinstance(x, (bytes, bytearray)) else str(x)), flush=True)


if __name__ == "__main__":
    main()
    # the package leaves threads running
    os._exit(0)
