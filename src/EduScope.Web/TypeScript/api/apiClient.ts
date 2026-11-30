export interface ApiResponse<T> {
  success: boolean;
  data: T | null;
  message: string | null;
  errors: Record<string, string[]> | null;
  correlationId: string | null;
}

export class ApiClient {
  private static token: string | null = typeof localStorage !== 'undefined' ? localStorage.getItem('eduscope_token') : null;

  public static setToken(token: string | null) {
    this.token = token;
    if (typeof localStorage !== 'undefined') {
      if (token) {
        localStorage.setItem('eduscope_token', token);
      } else {
        localStorage.removeItem('eduscope_token');
      }
    }
  }

  public static getToken(): string | null {
    if (this.token) return this.token;
    if (typeof localStorage !== 'undefined') {
      return localStorage.getItem('eduscope_token');
    }
    return null;
  }

  public static getBaseUrl(): string {
    if (typeof window !== 'undefined' && (window as any).EDUSCOPE_API_BASE) {
      return (window as any).EDUSCOPE_API_BASE;
    }
    return '';
  }

  public static getFullUrl(endpoint: string): string {
    if (endpoint.startsWith('http://') || endpoint.startsWith('https://')) {
      return endpoint;
    }
    const base = this.getBaseUrl().replace(/\/+$/, '');
    const cleanEndpoint = endpoint.startsWith('/') ? endpoint : `/${endpoint}`;
    return base ? `${base}${cleanEndpoint}` : cleanEndpoint;
  }

  public static async request<T>(endpoint: string, options: RequestInit = {}): Promise<ApiResponse<T>> {
    const headers: Record<string, string> = {
      'Content-Type': 'application/json',
      'Accept': 'application/json',
      ...(options.headers as Record<string, string> || {})
    };

    const token = this.getToken();
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    const fullUrl = this.getFullUrl(endpoint);

    try {
      const response = await fetch(fullUrl, {
        ...options,
        headers
      });

      if (response.status === 204) {
        return { success: true, data: null, message: null, errors: null, correlationId: null };
      }

      const json = await response.json();
      return json;
    } catch (error: any) {
      return {
        success: false,
        data: null,
        message: error.message || 'Network communication error occurred.',
        errors: null,
        correlationId: null
      };
    }
  }

  public static get<T>(endpoint: string): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, { method: 'GET' });
  }

  public static post<T>(endpoint: string, body: any): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, {
      method: 'POST',
      body: JSON.stringify(body)
    });
  }

  public static put<T>(endpoint: string, body: any): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, {
      method: 'PUT',
      body: JSON.stringify(body)
    });
  }

  public static delete<T>(endpoint: string): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, { method: 'DELETE' });
  }
}
