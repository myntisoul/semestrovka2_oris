using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Citadels.Shared.Protocol
{
    public class Message
    {
        public MessageType Type { get; set; }
        public JsonElement Payload { get; set; }
        public static Message Create<T>(MessageType type,  JsonElement payload)
        {
            return new Message
            {
                Type = type,
                Payload = JsonSerializer.SerializeToElement(payload)
            };
        }
        public T? GetPayload<T>()
        {
            return Payload.Deserialize<T>();
        }
    }
}
