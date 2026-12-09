import './App.css';
import { BrowserRouter as Router, Navigate, Route, Routes, useParams } from 'react-router-dom';
import { Box, Flex } from '@chakra-ui/react';

import Hotels from './pages/Hotels/Hotels';
import HotelDetails from './pages/HotelDetails/HotelDetails';
import RoomDetails from './pages/RoomDetails/RoomDetails';
import Navbar from './components/Navbar'; 
import Home from './components/Home'; 
import Apartments from './pages/Apartments/Apartments';
import ApartmentDetails from './pages/ApartmentDetails/ApartmentDetails';
import FAQ from './components/FAQ';
import Support from './components/Support';
import Login from './components/authorization/Login';
import Register from './components/authorization/Register';
import Checkout from './pages/Checkout/Checkout';
import Success from './components/checkout/Success';
import Fail from './components/checkout/Fail';
import Profile from './pages/Profile/Profile';
import CreateApartmentForm from './components/apartment/CreateApartmentForm';
import Footer from './components/Footer';
import Chat from './pages/Chat/Chat';
import UpdateApartmentForm from './components/apartment/UpdateApartmentForm';
import Pending from './components/checkout/Pending';
import NotFound from './pages/NotFound/NotFound';
import ForgotPassword from './pages/ForgotPassword/ForgotPassword';
import ScrollToTop from './components/ui/ScrollToTop';
import AdminLayout from './pages/Admin/AdminLayout';
import AdminOverview from './pages/Admin/AdminOverview';
import AdminHotels from './pages/Admin/AdminHotels';
import AdminConsistency from './pages/Admin/AdminConsistency';
import AssistantWidget from './components/assistant/AssistantWidget';
import AdminHotelRooms from './pages/Admin/AdminHotelRooms';
import useAccountSwitchReload from './hooks/useAccountSwitchReload';

// Old admin form URLs now open the matching place of the admin panel.
function LegacyHotelEdit() {
  const { id } = useParams();
  return <Navigate to={`/admin/hotels?edit=${id}`} replace />;
}

function LegacyRooms({ create }) {
  const { id } = useParams();
  return <Navigate to={`/admin/hotels/${id}/rooms${create ? '?new=1' : ''}`} replace />;
}

function App() {
  useAccountSwitchReload();

  return (
    <Router>
      <ScrollToTop />
      <Flex direction="column" minHeight="100vh">
        {/* Navbar is sticky itself; a wrapping block element would limit the sticky area. */}
        <Navbar />

        <Box as="main" flex="1">
          <Routes>
            <Route path="/" element={<Home />} />
            <Route path="/hotels" element={<Hotels />} />
            <Route path="/hotels/:id" element={<HotelDetails />} />
            <Route path="/hotels/:id/room/:number" element={<RoomDetails />} />

            <Route path="/admin" element={<AdminLayout />}>
              <Route index element={<AdminOverview />} />
              <Route path="hotels" element={<AdminHotels />} />
              <Route path="consistency" element={<AdminConsistency />} />
              <Route path="hotels/:id/rooms" element={<AdminHotelRooms />} />
              <Route path="hotels/create" element={<Navigate to="/admin/hotels?new=1" replace />} />
              <Route path="hotels/update/:id" element={<LegacyHotelEdit />} />
              <Route path="hotels/:id/rooms/create" element={<LegacyRooms create />} />
              <Route path="hotels/:id/rooms/update/:number" element={<LegacyRooms />} />
            </Route>

            <Route path="/apartments" element={<Apartments />} />
            <Route path="/apartments/:id" element={<ApartmentDetails />} />
            <Route path="/apartments/create" element={<CreateApartmentForm />} />
            <Route path="/apartments/:id/update" element={<UpdateApartmentForm />}/>
            <Route path="/apartments/:id/chats/:chatId" element={<Chat />} />

            <Route path="/checkout" element={<Checkout />} />
            <Route path="/checkout/success" element={<Success />} />     
            <Route path="/checkout/fail" element={<Fail/>} />
            <Route path="/checkout/pending" element={<Pending />} />

            <Route path="/profile" element={<Profile />} />

            <Route path="/faq" element={<FAQ />} />
            <Route path="/support" element={<Support />} />
            <Route path="/login" element={<Login />} />
            <Route path="/register" element={<Register />} />
            <Route path="/forgot-password" element={<ForgotPassword />} />
            <Route path="*" element={<NotFound />} />
          </Routes>
        </Box>

        <Box as="footer">
          <Footer />
        </Box>

        <AssistantWidget />
      </Flex>
    </Router>
  );
}

export default App;