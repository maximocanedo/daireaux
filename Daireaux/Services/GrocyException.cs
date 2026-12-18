using System;

namespace Daireaux.Services
{
    public class GrocyException : Exception
    {
        public int StatusCode { get; private set; }

        public GrocyException(string message, int statusCode = 0, Exception inner = null)
            : base(message, inner)
        {
            StatusCode = statusCode;
        }

        public bool IsUnauthorized { get { return StatusCode == 401; } }
    }
}
