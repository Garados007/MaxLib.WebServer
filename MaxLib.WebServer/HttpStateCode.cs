namespace MaxLib.WebServer
{
    public enum HttpStateCode
    {
        /// <summary>
        /// 100 - The request has not been rejected by the server so far. Used together
        /// with the "Expect: 100-continue" header field: the client may now continue
        /// sending its potentially very large request.
        /// </summary>
        Continue = 100,
        /// <summary>
        /// 101 - The server received a request with an "Upgrade" header field and
        /// agrees to switch to another protocol, for example from HTTP to WebSocket.
        /// </summary>
        SwitchingProtocols = 101,
        /// <summary>
        /// 102 - Sent to avoid a timeout while the server processes a long-running
        /// request.
        /// </summary>
        Processing = 102,
        /// <summary>
        /// 200 - The request succeeded and the response carries its result.
        /// </summary>
        OK = 200,
        /// <summary>
        /// 201 - The request succeeded and the requested resource was created before
        /// the response was sent. The "Location" header field may contain the address
        /// of the created resource.
        /// </summary>
        Created = 201,
        /// <summary>
        /// 202 - The request was accepted but will be processed later. Its success
        /// cannot be guaranteed.
        /// </summary>
        Accepted = 202,
        /// <summary>
        /// 203 - The request was processed, but the result is not necessarily complete
        /// or up to date.
        /// </summary>
        NonAuthoritativeInformation = 203,
        /// <summary>
        /// 204 - The request succeeded, but the response intentionally contains no data.
        /// </summary>
        NoContent = 204,
        /// <summary>
        /// 205 - The request succeeded; the client should reset the document view and
        /// clear form inputs.
        /// </summary>
        ResetContent = 205,
        /// <summary>
        /// 206 - The requested part was transferred successfully. Used together with a
        /// "Content-Range" header field or the multipart/byteranges content type. Lets
        /// clients download in parts, for example to resume a download or to split it
        /// into several streams.
        /// </summary>
        PartialContent = 206,
        /// <summary>
        /// 207 - The response contains an XML document with several status codes for
        /// operations that were carried out independently of each other (WebDAV).
        /// </summary>
        MultiStatus = 207,
        /// <summary>
        /// 208 - WebDAV, RFC 5842: the members of a WebDAV binding were already listed
        /// earlier in this response and are not repeated.
        /// </summary>
        AlreadyReported = 208,
        /// <summary>
        /// 226 - RFC 3229: the server fulfilled a GET request for the resource, and the
        /// response represents the result of one or more instance manipulations applied
        /// to the current instance.
        /// </summary>
        IMUsed = 226,
        /// <summary>
        /// 300 - The requested resource is available in several representations. The
        /// response contains a list of them. The "Location" header field may contain
        /// the address of the representation the server prefers.
        /// </summary>
        MultipleChoices = 300,
        /// <summary>
        /// Misspelled alias of <see cref="MultipleChoices"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.MultipleChoices instead. This misspelled alias will be removed in the next major version.")]
        MultipleChoises = MultipleChoices,
        /// <summary>
        /// 301 - The requested resource is now available at the address given in the
        /// "Location" header field (a redirect). The old address is no longer valid.
        /// </summary>
        MovedPermanently = 301,
        /// <summary>
        /// 302 - The requested resource is temporarily available at the address given
        /// in the "Location" header field. The old address stays valid. Browsers
        /// usually follow with a GET, even if the original request was a POST. In
        /// HTTP/1.1, 303 or 307 should be used instead, depending on the use case.
        /// </summary>
        Found = 302,
        /// <summary>
        /// 303 - The response to the request can be retrieved from the address given
        /// in the "Location" header field. The client should follow with a GET, even
        /// if the original request was a POST.
        /// </summary>
        SeeOther = 303,
        /// <summary>
        /// 304 - The requested resource has not changed since the client last
        /// requested it, so it is not transferred again (conditional requests and
        /// caching).
        /// </summary>
        NotModified = 304,
        /// <summary>
        /// 305 - The requested resource is only reachable through a proxy. The
        /// "Location" header field contains the proxy's address. Deprecated.
        /// </summary>
        UseProxy = 305,
        // 306 is reserved and no longer used.
        /// <summary>
        /// 307 - The requested resource is temporarily available at the address given
        /// in the "Location" header field. The old address stays valid. The client
        /// must follow with the same method as the original request (a POST is
        /// followed by a POST). This is the main difference to 302 and 303.
        /// </summary>
        TemporaryRedirect = 307,
        /// <summary>
        /// 308 - RFC 7538: the requested resource is now available at the address
        /// given in the "Location" header field and the old address is no longer
        /// valid. The client must follow with the same method as the original request
        /// (a POST is followed by a POST). This is the main difference to 301.
        /// </summary>
        PermanentRedirect = 308,
        /// <summary>
        /// 400 - The request message was malformed.
        /// </summary>
        BadRequest = 400,
        /// <summary>
        /// 401 - The request cannot be carried out without valid authentication. The
        /// "WWW-Authenticate" header field of the response says how to authenticate.
        /// </summary>
        Unauthorized = 401,
        /// <summary>
        /// 402 - Payment required. This status is reserved for future use.
        /// </summary>
        PaymentRequired = 402,
        /// <summary>
        /// 403 - The request was not carried out because the client lacks permission.
        /// Unlike 401, this decision does not depend on authentication, for example
        /// when a URL configured for HTTPS is requested over plain HTTP.
        /// </summary>
        Forbidden = 403,
        /// <summary>
        /// 404 - The requested resource was not found. This status code can also be
        /// used to reject a request without giving a reason.
        /// </summary>
        NotFound = 404,
        /// <summary>
        /// 405 - The request must use a different HTTP method (for example GET instead
        /// of POST). The "Allow" header field of the response lists the methods valid
        /// for the resource.
        /// </summary>
        MethodNotAllowed = 405,
        /// <summary>
        /// 406 - The requested resource is not available in the requested form. The
        /// response may list valid "Content-Type" values.
        /// </summary>
        NotAcceptable = 406,
        /// <summary>
        /// 407 - Like 401, but the client first has to authenticate with the proxy in
        /// use. The "Proxy-Authenticate" header field of the response says how to
        /// authenticate.
        /// </summary>
        ProxyAuthenticationRequired = 407,
        /// <summary>
        /// 408 - The server did not receive a complete request from the client within
        /// the time it allows.
        /// </summary>
        RequestTimeOut = 408,
        /// <summary>
        /// 409 - The request conflicts with the current state of the resource. For a
        /// PUT request this can be caused, for example, by someone else changing the
        /// resource in the meantime.
        /// </summary>
        Conflict = 409,
        /// <summary>
        /// 410 - The requested resource is no longer available and was removed
        /// permanently.
        /// </summary>
        Gone = 410,
        /// <summary>
        /// 411 - The request cannot be processed without a "Content-Length" header
        /// field.
        /// </summary>
        LengthRequired = 411,
        /// <summary>
        /// 412 - A precondition sent with the request, for example in an "If-Match"
        /// header field, was not met.
        /// </summary>
        PreconditionFailed = 412,
        /// <summary>
        /// 413 - The request was too large for the server to process. A "Retry-After"
        /// header field in the response may tell the client that the request could be
        /// processed at a later time.
        /// </summary>
        ContentTooLarge = 413,
        /// <summary>
        /// Former name of <see cref="ContentTooLarge"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.ContentTooLarge (the RFC 9110 name) instead. This alias will be removed in the next major version.")]
        RequestEntityTooLarge = ContentTooLarge,
        /// <summary>
        /// 414 - The request URL was too long. A common cause is an endless redirect
        /// loop.
        /// </summary>
        UriTooLong = 414,
        /// <summary>
        /// Former name of <see cref="UriTooLong"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.UriTooLong (the RFC 9110 name) instead. This alias will be removed in the next major version.")]
        RequestUrlTooLong = UriTooLong,
        /// <summary>
        /// 415 - The request content was sent with an invalid or unsupported media
        /// type.
        /// </summary>
        UnsupportedMediaType = 415,
        /// <summary>
        /// 416 - The requested part of the resource is invalid or not available on the
        /// server.
        /// </summary>
        RangeNotSatisfiable = 416,
        /// <summary>
        /// Former name of <see cref="RangeNotSatisfiable"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.RangeNotSatisfiable (the RFC 9110 name) instead. This alias will be removed in the next major version.")]
        RequestedRangeNotSatisfiable = RangeNotSatisfiable,
        /// <summary>
        /// 417 - Used together with an "Expect" header field: the server cannot meet
        /// the behavior requested there.
        /// </summary>
        ExpectationFailed = 417,
        /// <summary>
        /// 418 - An IETF April Fools' joke from RFC 2324, the Hyper Text Coffee Pot
        /// Control Protocol (HTCPCP). In that joke protocol for making coffee, it says
        /// that a teapot was used by mistake instead of a coffee pot. The code is not
        /// part of HTTP, but some websites use it anyway.
        /// </summary>
        ImATeapot = 418,
        /// <summary>
        /// 420 - Proposed in W3C PEP (Working Draft, 21 November 1997) to report that a
        /// condition was not fulfilled. Not part of HTTP.
        /// </summary>
        PolicyNotFulfilled = 420,
        /// <summary>
        /// 421 - The request was sent to a server that cannot produce a response for
        /// the combination of scheme and authority in the target URI (RFC 9110). The
        /// client may retry the request over a different connection.
        /// </summary>
        MisdirectedRequest = 421,
        /// <summary>
        /// Former name of <see cref="MisdirectedRequest"/>, kept for compatibility.
        /// Clients interpret 421 as <see cref="MisdirectedRequest"/>, not as a
        /// connection limit.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.MisdirectedRequest (the RFC 9110 name) instead. This alias will be removed in the next major version.")]
        ThereAreTooManyConnectionsFromYourInternetAddress = MisdirectedRequest,
        /// <summary>
        /// 422 - Used when neither 415 nor 400 would be appropriate, but the request
        /// is still rejected, for example because of semantic errors.
        /// </summary>
        UnprocessableContent = 422,
        /// <summary>
        /// Former name of <see cref="UnprocessableContent"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.UnprocessableContent (the RFC 9110 name) instead. This alias will be removed in the next major version.")]
        UnprocessableEntity = UnprocessableContent,
        /// <summary>
        /// 423 - The requested resource is currently locked.
        /// </summary>
        Locked = 423,
        /// <summary>
        /// 424 - The request could not be carried out because it depends on a previous
        /// request that failed.
        /// </summary>
        FailedDependency = 424,
        /// <summary>
        /// 425 - The server refuses to process a request that might be replayed, for
        /// example one sent as TLS early data (RFC 8470).
        /// </summary>
        TooEarly = 425,
        /// <summary>
        /// Former name of <see cref="TooEarly"/>, kept for compatibility. The name
        /// comes from a WebDAV draft that never became a standard.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.TooEarly (the registered name, RFC 8470) instead. This alias will be removed in the next major version.")]
        UnorderedCollection = TooEarly,
        /// <summary>
        /// 426 - The server refuses the request with the current protocol and will
        /// only process it after the client upgrades to the protocol named in the
        /// "Upgrade" header field of the response.
        /// </summary>
        UpgradeRequired = 426,
        /// <summary>
        /// 428 - The server requires the request to be conditional. This prevents lost
        /// updates from race conditions: a change or deletion only happens if the
        /// client bases it on the current state of the resource, for example by
        /// sending the current ETag.
        /// </summary>
        PreconditionRequired = 428,
        /// <summary>
        /// 429 - The client sent too many requests within a given amount of time.
        /// </summary>
        TooManyRequests = 429,
        /// <summary>
        /// 431 - A single header field or the header as a whole exceeded the maximum
        /// length.
        /// </summary>
        RequestHeaderFieldsTooLarge = 431,
        /// <summary>
        /// 500 - A generic status code for unexpected server errors.
        /// </summary>
        InternalServerError = 500,
        /// <summary>
        /// 501 - The server does not provide the functionality needed to process the
        /// request, for example because the HTTP method is unknown or unsupported.
        /// </summary>
        NotImplemented = 501,
        /// <summary>
        /// 502 - The server, acting as a gateway or proxy, received an invalid response
        /// from the server behind it.
        /// </summary>
        BadGateway = 502,
        /// <summary>
        /// 503 - The server is temporarily unavailable, for example because of overload
        /// or maintenance. A "Retry-After" header field in the response may tell the
        /// client when the request could be processed.
        /// </summary>
        ServiceUnavailable = 503,
        /// <summary>
        /// Misspelled alias of <see cref="ServiceUnavailable"/>, kept for compatibility.
        /// </summary>
        [System.Obsolete("Use HttpStateCode.ServiceUnavailable instead. This misspelled alias will be removed in the next major version.")]
        ServiceUnavaible = ServiceUnavailable,
        /// <summary>
        /// 504 - The server, acting as a gateway or proxy, did not receive a response
        /// from the server or service behind it within the allowed time.
        /// </summary>
        GatewayTimeOut = 504,
        /// <summary>
        /// 505 - The server does not support or refuses the HTTP major version used in
        /// the request.
        /// </summary>
        HttpVersionNotSupported = 505,
        /// <summary>
        /// 506 - Content negotiation for the request results in a circular reference.
        /// </summary>
        VariantAlsoNegotiates = 506,
        /// <summary>
        /// 507 - The request could not be processed because the server currently does
        /// not have enough storage space.
        /// </summary>
        InsufficientStorage = 507,
        /// <summary>
        /// 508 - The operation was not carried out because it would have run into an
        /// endless loop. Defined in the WebDAV binding extension (RFC 5842), because
        /// bindings can create cyclic paths to WebDAV resources.
        /// </summary>
        LoopDetected = 508,
        /// <summary>
        /// 509 - The request was rejected because it would exceed the available
        /// bandwidth. An unofficial extension used by some servers.
        /// </summary>
        BandwidthLimitExceeded = 509,
        /// <summary>
        /// 510 - The request does not contain all information the requested server
        /// extension requires.
        /// </summary>
        NotExtended = 510,
    }
}
